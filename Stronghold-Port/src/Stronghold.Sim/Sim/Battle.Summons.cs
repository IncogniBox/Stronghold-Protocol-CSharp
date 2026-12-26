// Stronghold.Sim / Battle.Summons.cs
//
// 逐行移植自原工程 server/sim/battle/summons.js：召唤物与装置——按主人的 loadout 取 token def、技能是否产出某个 token、
// spawnToken、spawnDevice，以及开战摆放的关卡装置（箱子 / 射击台）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public sealed partial class Battle
    {
        /// <summary>关卡（normalizeStage 的结果：rows/legend/devices…）。</summary>
        public Dictionary<string, object> stage;

        /// <summary>`tokenId` 作为 `owner`（己方单位或 chess id）召唤出来时的 def。</summary>
        public Dictionary<string, object> TokenDefOf(string tokenId, object owner = null) => TokenDef(tokenId, owner, null);

        /// <summary>干员选定的技能 / 模组是否产出 `tokenId`（DATA.md §14 sources）。</summary>
        public bool ProducesToken(Unit owner, string tokenId, Dictionary<string, object> def = null)
        {
            if (owner == null || owner.kind != "op") return true;
            var d = def ?? TokenDef(tokenId, owner, null);
            var src = Get(d, "sources") as List<object>;
            if (src == null || src.Contains("skill") || src.Contains("talent")) return true;
            var vs = Get(data?.RawToken(tokenId), "variants") as Dictionary<string, object>;
            string id = Str(Get(owner.def, "tokenOwner")) ?? owner.defId ?? "";
            if (vs != null)
            {
                if (vs.ContainsKey(id)) return false;
                string alt = id.EndsWith("_b", StringComparison.Ordinal) ? id.Substring(0, id.Length - 2) + "_a" : id;
                if (vs.ContainsKey(alt)) return false;
            }
            return true;
        }

        /// <summary>生成（并部署）一个召唤物；返回单位，失败 null。</summary>
        public Unit SpawnToken(object owner, string tokenId, double row, double col, Dictionary<string, object> opts = null)
        {
            opts = opts ?? new Dictionary<string, object>(StringComparer.Ordinal);
            // 0.4：雷霞追猎者是连续实体，需要显式坐标；不占部署格
            bool lethaniaPursuit = Get(opts, "lethaniaPursuit") is bool lp0 && lp0;
            var position = Get(opts, "position") as Dictionary<string, object>;
            if (lethaniaPursuit && (position == null
                || !(Get(position, "x") is double px && !double.IsNaN(px) && !double.IsInfinity(px))
                || !(Get(position, "y") is double py && !double.IsNaN(py) && !double.IsInfinity(py)))) return null;
            var ownerUnit = owner as Unit;
            object pid = ownerUnit != null ? ownerUnit.ownerId : owner;
            var ps = GetPlayer(pid) ?? ownerUnit?.player as PlayerState;
            var def = Get(opts, "def") is Dictionary<string, object> inlineDef
                ? SimData.NormalizeToken(tokenId, inlineDef)
                : TokenDef(tokenId, ownerUnit, null);
            if (def == null) { Log("unknown token " + tokenId); return null; }
            var ownerLoadout = Get(ownerUnit?.def, "loadout") as Dictionary<string, object>;
            bool skillDefault = !(ownerLoadout != null && ownerLoadout.TryGetValue("skillIsDefault", out var sid)
                && sid is bool sib && !sib);
            if (!opts.ContainsKey("def") && !Json.Truthy(Get(opts, "anySource")) && ownerUnit != null
                && !skillDefault && !ProducesToken(ownerUnit, tokenId, def))
            {
                Log((ownerUnit.defId ?? "") + " (skill " + (Get(ownerLoadout, "skillIndex") ?? "?") + ") does not produce " + tokenId);
                return null;
            }
            if (row != Math.Floor(row) || col != Math.Floor(col) || !grid.InRect((int)row, (int)col)) return null;
            int k = (int)row * Constants.COLS + (int)col;
            bool occupied = _occ.TryGetValue(k, out var occ) && occ != null && occ.alive;
            if (!lethaniaPursuit && occupied && !Json.Truthy(Get(opts, "force"))) return null;
            object dirOpt = Get(opts, "dir") ?? Get(opts, "facing");
            string dir = dirOpt != null ? Dir.Norm(Str(dirOpt))
                : ownerUnit != null ? ownerUnit.dir : ps != null ? ps.dir : Dir.DEFAULT;
            var u = MakeAlly(ps, def, "token", row, col, new AllyExtra { ownerUnit = ownerUnit, dir = dir });
            if (lethaniaPursuit) { u.mem["lethaniaPursuit"] = true; _lethaniaPursuers = true; }
            if (Get(opts, "stats") is Dictionary<string, object> stats)
                foreach (var kv in stats)
                    if (kv.Value is double sv && !double.IsNaN(sv) && !double.IsInfinity(sv)) u.@base[kv.Key] = sv;
            SetupUnit(u, Get(opts, "kit") as Dictionary<string, object>);
            if (Json.Truthy(Get(opts, "untargetable")))
                AddBuff(u, new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["key"] = "trait:untargetable",
                    ["flags"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["untargetable"] = true },
                    ["persist"] = true, ["allowDead"] = true,
                });
            if (!Deploy(u, new DeployOpts
            {
                initial = false,
                preBattleAggroSeq = Get(opts, "preBattleAggroSeq") is double pa ? (int)pa : (int?)null,
                mobilePosition = lethaniaPursuit
                    ? new[] { BattleUtil.Fin(Get(position, "x"), 0), BattleUtil.Fin(Get(position, "y"), 0) }
                    : null,
            }))
            {
                // 格子还是被占着（即使 force）：丢掉半成品召唤物与它的 hook
                u.removed = true;
                OffOwner(u);
                return null;
            }
            if (Get(opts, "hp") != null && BattleUtil.Fin(Get(opts, "hp"), double.NaN) is double hpv
                && !double.IsNaN(hpv) && !double.IsInfinity(hpv))
                u.hp = Math.Max(1, Math.Min(u.s.maxHp, hpv));
            if (BattleUtil.Fin(Get(opts, "duration"), 0) > 0 && Get(opts, "duration") is double dur && !double.IsInfinity(dur))
                After(dur, (b, s) => { if (u.alive) Retreat(u, "expired", true); }, u);
            return u;
        }

        /// <summary>生成一个关卡装置（箱子等）。</summary>
        public Unit SpawnDevice(string key, double row, double col, Dictionary<string, object> opts = null)
        {
            opts = opts ?? new Dictionary<string, object>(StringComparer.Ordinal);
            if (row != Math.Floor(row) || col != Math.Floor(col) || !grid.InRect((int)row, (int)col)) return null;
            if (_occ.TryGetValue((int)row * Constants.COLS + (int)col, out var occ) && occ != null && occ.alive) return null;
            if (DownOn((int)row, (int)col) != null) return null;
            double hp = BattleUtil.Fin(Get(opts, "hp"), 100);
            double bat = BattleUtil.Fin(Get(opts, "bat"), 1), aspd = BattleUtil.Fin(Get(opts, "aspd"), 100);
            var def = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["type"] = "device", ["id"] = key, ["baseId"] = key,
                ["name"] = Get(opts, "name") ?? key, ["tier"] = 0.0, ["golden"] = false,
                ["profession"] = "DEVICE", ["subProf"] = null,
                ["stats"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["maxHp"] = hp > 0 ? hp : 100,
                    ["atk"] = Math.Max(0, BattleUtil.Fin(Get(opts, "atk"), 0)),
                    ["def"] = Math.Max(0, BattleUtil.Fin(Get(opts, "def"), 0)),
                    ["res"] = Math.Min(100, Math.Max(0, BattleUtil.Fin(Get(opts, "res"), 0))),
                    ["aspd"] = aspd > 0 ? aspd : 100,
                    ["bat"] = bat > 0 ? bat : 1,
                    ["blockCnt"] = Math.Max(0, BattleUtil.Fin(Get(opts, "blockCnt"), 99)),
                    ["cost"] = 0.0, ["respawnTime"] = 0.0, ["spRecovery"] = 0.0,
                    ["tauntLevel"] = -1.0, ["massLevel"] = 0.0, ["hpRecoveryPerSec"] = 0.0,
                },
                ["rangeGrid"] = new List<object> { new List<object> { 0.0, 0.0 } },
                ["skill"] = null, ["talents"] = new List<object>(), ["spine"] = key, ["avatar"] = key,
            };
            string devDir = Get(opts, "dir") != null ? Str(Get(opts, "dir")) : null;
            var u = MakeAlly(null, def, "device", row, col,
                devDir != null ? new AllyExtra { dir = devDir } : new AllyExtra());
            u.ownerId = null;
            u.kit = new Dictionary<string, object>(StringComparer.Ordinal);
            u.profile = new UnitProfile { noAttack = true, maxTargets = 0 };
            u.skill = new SkillRuntime(this, u, new Dictionary<string, object>(StringComparer.Ordinal), null,
                new Dictionary<string, object>(StringComparer.Ordinal));
            u.obstacle = Json.Truthy(Get(opts, "obstacle"));
            u.obstacleKind = Equals(Get(opts, "obstacleKind"), "block") ? "block" : "crate";
            u.alive = true;
            u.deployed = true;
            u.ground = true;
            u.MarkDirty();
            u.hp = u.s.maxHp;
            u.deploySeq = ++_deploySeq;
            u.aggroSeq = u.deploySeq;
            u.deployedAt = time;
            u.rangeKeys = new List<int>();
            _occ[(int)row * Constants.COLS + (int)col] = u;
            if (u.obstacle) grid.SetObstacle((int)row, (int)col, true, u.obstacleKind);
            Ev(new List<object> { "spawn", Snapshot.UnitInfo(u) });
            if (HasHook("deploy")) Emit("deploy", new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["unit"] = u, ["initial"] = !started,
            });
            return u;
        }

        /// <summary>开战摆放关卡装置：箱子（可破坏障碍）与射击台 / mounds（硬障碍 + 抬高）。</summary>
        public void SpawnStageDevices()
        {
            if (Get(opts, "devices") is bool dvOff && !dvOff) return;
            if (!(Get(stage, "devices") is List<object> devices)) return;
            foreach (var dd in devices)
            {
                if (!(dd is Dictionary<string, object> d)) continue;
                var raw = Get(d, "raw") as Dictionary<string, object>;
                bool act = raw != null && Get(raw, "active") is bool ra ? ra
                    : !Json.Truthy(Get(d, "hidden")) && !(Get(d, "active") is bool da && !da);
                if (!act) continue;
                double dr = BattleUtil.Fin(Get(d, "row"), -1), dc = BattleUtil.Fin(Get(d, "col"), -1);
                string role = Get(d, "role") as string;
                if (role == "platform" || role == "mound")
                {
                    // 射击台 / mounds：硬挡地面移动；站在上面的干员被抬高（不阻挡）
                    if (!grid.InRect((int)dr, (int)dc)) continue;
                    grid.SetObstacle((int)dr, (int)dc, true);
                    _elevated.Add((int)dr * Constants.COLS + (int)dc);
                    continue;
                }
                string key = Get(d, "key") as string;
                (double hp, string name)? spec = null;
                if (key == "trap_1105_accrate") spec = (Constants.OBSTACLE_DEVICES.trap_1105_accrate.hp,
                    Constants.OBSTACLE_DEVICES.trap_1105_accrate.name);
                else if (role == "crate")
                    spec = (Get(Get(d, "stats") as Dictionary<string, object>, "maxHp") is double mh ? mh : 100,
                        Get(d, "name") as string);
                if (spec == null) continue;
                if (!grid.InRect((int)dr, (int)dc)) continue;
                if (_occ.TryGetValue((int)dr * Constants.COLS + (int)dc, out var occu) && occu != null) continue;
                SpawnDevice(key, dr, dc, new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["hp"] = spec.Value.hp, ["obstacle"] = true, ["name"] = spec.Value.name,
                });
            }
        }
    }
}
