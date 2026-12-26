// Stronghold.Sim / Content/BondsAddon.cs
//
// 逐行移植自原工程 server/sim/content/bonds/addon/battle.js（15 条追加盟约的战斗侧）。
// 精准 / 迅捷 / 灵巧 / 奥术 / 坚守 / 助力 / 突袭 / 不屈 / 协防 / 独行 / 绝技。
// 所有数值来自 data/bonds.json 的 `env_gbuff_new` 黑板；ATK/DEF/HP 的 +X% 走「直接乘算」桶。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class BondsAddon
    {
        public const string ID_PRECH = "preciShip";
        public const string ID_SWIFT = "swiftShip";
        public const string ID_SKILL = "skillfulShip";
        public const string ID_ARCANE = "arcaneShip";
        public const string ID_STEAD = "steadShip";
        public const string ID_DEPUT = "deputShip";
        public const string ID_RAID = "raidShip";
        public const string ID_INDOM = "indomShip";
        public const string ID_EMPTY = "emptyShip";
        public const string ID_SOLO = "soloShip";
        public const string ID_SUNT = "suntShip";

        public const string KEY_PRECI = "bond:preciShip";
        public const string KEY_STEAD = "bond:steadShip";
        public const string KEY_DEPUT = "bond:deputShip";
        public const string KEY_SKILLFUL = "bond:skillfulShip";
        public const string KEY_RAID = "bond:raidShip";
        public const string KEY_RAID_ASPD = "bond:raidShip:aspd";
        public const string KEY_EMPTY = "bond:emptyShip";
        public const string KEY_EMPTY_DMG = "bond:emptyShip:dmg";
        public const string KEY_SOLO = "bond:soloShip";
        public const string KEY_SUNT = "bond:suntShip";
        public const string KEY_ARCANE = "bond:arcaneShip";

        static readonly string[] ALL_IDS =
        {
            ID_PRECH, ID_SWIFT, ID_SKILL, ID_ARCANE, ID_STEAD, ID_DEPUT, ID_RAID, ID_INDOM, ID_EMPTY, ID_SOLO, ID_SUNT,
        };

        static readonly HashSet<string> LAYERED = new HashSet<string>(StringComparer.Ordinal)
        {
            ID_PRECH, ID_SWIFT, ID_SKILL, ID_ARCANE, ID_STEAD, ID_DEPUT, ID_RAID, ID_INDOM,
        };

        const string STEAD_CD = "bond:steadShip:cd";
        const double AURA_POLL = 0.25;
        const double RAID_POLL = 0.25;
        const int RAID_SEARCH = 2;
        const int RAID_TARGETS = 8;

        // GEO.FIELD（shared/constants.js）与 FIELD_COLS 的图幅语义
        const int GEO_FIELD_R0 = 9, GEO_FIELD_R1 = 12, GEO_FIELD_C0 = 2;

        static object G(object o, string k) => KitShared.Get(o, k);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);
        static Dictionary<string, object> O(object o, string k) => KitShared.Obj(o, k);
        static bool Fin(double v) => !double.IsNaN(v) && !double.IsInfinity(v);
        static int JsRound(double v) => (int)Math.Floor(v + 0.5);

        /// <summary>奥术易伤 mods（applyStrongest 用）。</summary>
        static Dictionary<string, double> ArcaneMods(double? v)
            => new Dictionary<string, double>(StringComparer.Ordinal) { ["artsTakenMul"] = v ?? 0 };

        /// <summary>`env_gbuff_new` 黑板（只有数值）。</summary>
        public static Dictionary<string, object> BondBb(Battle b, string bondId)
            => ContentSupport.BuffParams(ContentSupport.BondRecord(b, bondId), "env_gbuff_new")
               ?? new Dictionary<string, object>(StringComparer.Ordinal);

        /// <summary>迅捷 / 不屈 触发概率 p = min(1, base_prob + prob_per_stack·L)。</summary>
        public static double ProcChance(Dictionary<string, object> bb, double L)
            => Math.Max(0, Math.Min(1, Num(G(bb, "base_prob")) + Num(G(bb, "prob_per_stack")) * L));

        // =================================================================================================================
        // 每玩家状态

        sealed class AddonState
        {
            public object pid;
            public List<Unit> ops;
            public Dictionary<string, double> tiers = new Dictionary<string, double>(StringComparer.Ordinal);
            public Dictionary<string, Dictionary<string, object>> bb = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            public Dictionary<string, HashSet<Unit>> members = new Dictionary<string, HashSet<Unit>>(StringComparer.Ordinal);
            public bool raidMilestone;
            public Dictionary<string, object> raidMods;
            public Dictionary<string, double> raidModsDbl;
            public double arcaneMul, arcaneLowMul;
            public bool auraWide;
            public Dictionary<string, object> auraMods;
            public double? auraAspd;
            public HashSet<Unit> aura, auraNext;
            public bool pending;
        }

        static string PidKey(object pid) => Convert.ToString(pid, System.Globalization.CultureInfo.InvariantCulture) ?? "";

        static AddonState MakeState(Battle b, PlayerState p)
        {
            var ops = ContentSupport.PlayerOps(b, p.playerId);
            var st = new AddonState { pid = p.playerId, ops = ops };
            foreach (var id in ALL_IDS)
            {
                double t = ContentSupport.BondTier(b, p.playerId, id);
                if (t <= 0) continue;
                st.tiers[id] = t;
                st.bb[id] = BondBb(b, id);
                st.members[id] = new HashSet<Unit>(ops.Where(u => ContentSupport.IsMember(b, u, id)));
            }
            return st;
        }

        static double L(Battle b, AddonState st, string id) => ContentSupport.BondLayers(b, st.pid, id);

        // =================================================================================================================
        // 整场被动（层数变化时重算；passiveBuff 同 key 替换 → 幂等）

        static void ApplyPassives(Battle b, AddonState st)
        {
            if (st.tiers.ContainsKey(ID_PRECH))
            {
                var bb = st.bb[ID_PRECH];
                bool wide = st.tiers[ID_PRECH] >= 2;
                var mods = ContentSupport.DirectMods(atk: Num(G(bb, "base_atk")) + Num(G(bb, "atk_per_stack")) * L(b, st, ID_PRECH));
                if (wide)
                {
                    mods["defIgnorePct"] = Num(G(bb, "power_def_penetrate"));
                    mods["resIgnorePct"] = Num(G(bb, "power_magic_resist_penetrate"));
                }
                foreach (var u in st.ops)
                {
                    bool ranged = Convert.ToString(G(u.def, "position")) == "RANGED";
                    if (st.members[ID_PRECH].Contains(u) || (wide && ranged))
                        ContentSupport.PassiveBuff(b, u, KEY_PRECI, mods);
                }
            }
            if (st.tiers.ContainsKey(ID_STEAD))
            {
                var bb = st.bb[ID_STEAD];
                var mods = ContentSupport.DirectMods(hp: Num(G(bb, "base_max_hp")) + Num(G(bb, "max_hp_per_stack")) * L(b, st, ID_STEAD));
                foreach (var u in st.ops) ContentSupport.PassiveBuff(b, u, KEY_STEAD, mods);
            }
            if (st.tiers.ContainsKey(ID_DEPUT))
            {
                var bb = st.bb[ID_DEPUT];
                var mods = ContentSupport.DirectMods(def: Num(G(bb, "base_def")) + Num(G(bb, "def_per_stack")) * L(b, st, ID_DEPUT),
                    extra: KitShared.M("redeployMul", Math.Max(0, 1 + Num(G(bb, "respawn_time")))));
                foreach (var u in st.ops) ContentSupport.PassiveBuff(b, u, KEY_DEPUT, mods);
            }
            if (st.tiers.ContainsKey(ID_RAID))
            {
                var bb = st.bb[ID_RAID];
                double lv = L(b, st, ID_RAID);
                double milestone = Num(G(bb, "power_bond_stack_cnt"), double.PositiveInfinity);
                if (lv >= milestone)
                {
                    var mods = KitShared.M("aspd", Num(G(bb, "power_attack_speed")));
                    foreach (var u in st.ops) ContentSupport.PassiveBuff(b, u, KEY_RAID_ASPD, mods);
                    if (!st.raidMilestone)
                    {
                        st.raidMilestone = true;
                        foreach (var u in st.members[ID_RAID])
                            if (ContentSupport.OnField(u))
                            {
                                ContentSupport.FxOn(b, "bondMilestone", u, KEY_RAID, "aspd");
                                break;
                            }
                    }
                }
                RaidMods(bb, lv, out st.raidMods, out st.raidModsDbl);
                foreach (var u in st.members[ID_RAID])
                {
                    var bf = u.FindBuff(KEY_RAID);
                    if (bf != null)
                    {
                        bf.mods = st.raidModsDbl;
                        u.MarkDirty();
                    }
                }
            }
            if (st.tiers.ContainsKey(ID_ARCANE))
            {
                var bb = st.bb[ID_ARCANE];
                double m = Num(G(bb, "base_damage_scale"), 1) + Num(G(bb, "damage_scale_per_stack")) * L(b, st, ID_ARCANE);
                st.arcaneMul = Math.Max(0, m);
                st.arcaneLowMul = Math.Max(0, m * Num(G(bb, "power_weak_scale"), 1));
            }
            if (st.tiers.ContainsKey(ID_SKILL))
            {
                var bb = st.bb[ID_SKILL];
                double lv = L(b, st, ID_SKILL);
                double v = Num(G(bb, "base_attack_speed")) + Num(G(bb, "attack_speed_per_stack")) * lv;
                if (st.auraAspd == null || st.auraAspd.Value != v)
                {
                    st.auraMods = KitShared.M("aspd", v);
                    st.auraAspd = v;
                }
                st.auraWide = lv >= Num(G(bb, "power_bond_stack_cnt"), double.PositiveInfinity);
            }
        }

        static void RaidMods(Dictionary<string, object> bb, double lv,
            out Dictionary<string, object> obj, out Dictionary<string, double> dbl)
        {
            var mods = ContentSupport.DirectMods(
                atk: Num(G(bb, "base_atk")) + Num(G(bb, "atk_per_stack")) * lv,
                hp: Num(G(bb, "base_max_hp")) + Num(G(bb, "max_hp_per_stack")) * lv);
            double aspd = Num(G(bb, "base_attack_speed")) + Num(G(bb, "attack_speed_per_stack")) * lv;
            if (aspd != 0) mods["aspd"] = aspd;
            obj = mods;
            dbl = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var kv in mods) dbl[kv.Key] = Convert.ToDouble(kv.Value, System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>与层数无关的被动（协防 / 独行 / 绝技），只挂一次。</summary>
        static void ApplyStatic(Battle b, AddonState st)
        {
            if (st.tiers.ContainsKey(ID_EMPTY))
            {
                var bb = st.bb[ID_EMPTY];
                double taken = Math.Max(0, 1 - Num(G(bb, "damage_resistance")));
                foreach (var u in st.ops)
                {
                    ContentSupport.PassiveBuff(b, u, KEY_EMPTY, KitShared.M("physTakenMul", taken, "artsTakenMul", taken));
                    if (st.members[ID_EMPTY].Contains(u))
                    {
                        double scale = Num(ContentSupport.IsElite(u) ? G(bb, "damage_scale_extra") : G(bb, "damage_scale_normal"), 1);
                        ContentSupport.PassiveBuff(b, u, KEY_EMPTY_DMG, KitShared.M("dmgDealtMul", scale));
                    }
                }
            }
            if (st.tiers.ContainsKey(ID_SOLO))
            {
                var bb = st.bb[ID_SOLO];
                var mods = ContentSupport.DirectMods(atk: Num(G(bb, "atk")), hp: Num(G(bb, "max_hp")));
                foreach (var u in st.members[ID_SOLO]) ContentSupport.PassiveBuff(b, u, KEY_SOLO, mods);
            }
            if (st.tiers.ContainsKey(ID_SUNT))
            {
                var bb = st.bb[ID_SUNT];
                var mods = ContentSupport.DirectMods(atk: Num(G(bb, "power_atk")));
                foreach (var u in st.ops)
                {
                    if (!ContentSupport.IsElite(u)) continue;
                    ContentSupport.PassiveBuff(b, u, KEY_SUNT, mods);
                    if (st.tiers[ID_SUNT] >= 2) SuntSpCost(u, bb);
                }
            }
        }

        static void SuntSpCost(Unit u, Dictionary<string, object> bb)
        {
            var sk = u?.skill;
            if (sk == null || sk.noSkill) return;
            if (Json.Truthy(u.mem.TryGetValue(KEY_SUNT, out var mv) ? mv : null)) return;
            u.mem[KEY_SUNT] = true;
            sk.spCostMul = sk.spCostMul * Num(G(bb, "sp_ratio"), 1);
        }

        // =================================================================================================================
        // 灵巧 光环

        static void UpdateAura(Battle b, AddonState st)
        {
            var mods = st.auraMods;
            if (mods == null) return;
            var next = st.auraNext ?? (st.auraNext = new HashSet<Unit>());
            next.Clear();
            var offs = st.auraWide ? ContentSupport.N8 : ContentSupport.N4;
            foreach (var m in st.members[ID_SKILL])
            {
                bool active = ContentSupport.OnField(m);
                // isDown 也覆盖自愿 / 强制离场；只有被打倒才保留光环。
                if (!active && (m.removeReason != "killed" || !b.IsDown(m))) continue;
                if (active) next.Add(m);
                // 倒下的成员仍覆盖它等待再部署的那一格。
                int r, c;
                if (active) { r = m.tileR; c = m.tileC; }
                else { var rest = b.RestTile(m); r = rest[0]; c = rest[1]; }
                foreach (var off in offs)
                {
                    var a = b.UnitAt(r + off[0], c + off[1]);
                    if (a != null && a.kind == "op" && Equals(a.ownerId, st.pid) && ContentSupport.OnField(a)) next.Add(a);
                }
            }
            var cur = st.aura ?? (st.aura = new HashSet<Unit>());
            foreach (var u in cur) if (!next.Contains(u)) b.RemoveBuff(u, KEY_SKILLFUL);
            foreach (var u in next)
            {
                var bf = u.FindBuff(KEY_SKILLFUL);
                if (bf == null) b.AddBuff(u, KitShared.M("key", KEY_SKILLFUL, "mods", mods));
                else if (!ReferenceEquals(bf.mods, st.auraMods))
                {
                    bf.mods = ToDbl(mods);
                    u.MarkDirty();
                }
            }
            st.aura = next;
            st.auraNext = cur;
        }

        static Dictionary<string, double> ToDbl(Dictionary<string, object> m)
        {
            var outp = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var kv in m) outp[kv.Key] = Convert.ToDouble(kv.Value, System.Globalization.CultureInfo.InvariantCulture);
            return outp;
        }

        // =================================================================================================================
        // 突袭 换位

        /// <summary>成员攻击范围（相对格）：自身范围格 + rangeExtend，按朝向旋转，扁平 [dRow, dCol, …]。</summary>
        static List<int> RaidReach(Unit u)
        {
            string d = Dir.Norm(u.dir);
            var outp = new List<int>();
            object grid = u.rangeGrid ?? KitShared.L(KitShared.L(0, 0));
            foreach (var cell in LoadoutRecord.ExtendedGrid(grid, Num(u.s.rangeExtend)))
            {
                var rot = Dir.RotateOffset(cell.r, cell.c, d);
                outp.Add(rot.r);
                outp.Add(rot.c);
            }
            return outp;
        }

        /// <summary>#475：多人 boss/hidden 突袭可用缺席队友的部署半场。</summary>
        static bool RaidBoard(Battle b, int r, int c)
        {
            if (b.OnFieldBoard(r, c)) return true;
            return b.modeId != null && b.modeId.StartsWith("mode_multi_", StringComparison.Ordinal)
                && (b.kind == "boss" || b.kind == "hidden")
                && r >= GEO_FIELD_R0 + Constants.BOSS_ROW_OFFSET && r <= GEO_FIELD_R1 + Constants.BOSS_ROW_OFFSET
                && c >= GEO_FIELD_C0 && c <= Constants.COLS - 1 - GEO_FIELD_C0;
        }

        /// <summary>跳到敌人 e 的落点，或 null。</summary>
        static List<int> RaidTile(Battle b, Unit u, Unit e, List<int> reach)
        {
            int er = JsRound(e.y), ec = JsRound(e.x);
            bool ranged = Convert.ToString(G(u.def, "position")) == "RANGED";
            var body = Body.BodyKeys(e);
            int bR0 = int.MaxValue, bR1 = -1, bC0 = int.MaxValue, bC1 = -1;
            foreach (var k in body)
            {
                int br = k / Constants.COLS, bc = k - br * Constants.COLS;
                bR0 = Math.Min(bR0, br); bR1 = Math.Max(bR1, br);
                bC0 = Math.Min(bC0, bc); bC1 = Math.Max(bC1, bc);
            }
            var path = !ranged && u.s.blockCnt > 0 ? b.GroundPathTiles() : null;
            List<int> best = null;
            int bp = 2;
            double bd = double.PositiveInfinity;
            Cell bo = default;
            bool hasBo = false;
            foreach (var k in body)
            {
                int br = k / Constants.COLS, bc = k - br * Constants.COLS;
                for (int i = 0; i < reach.Count; i += 2)
                {
                    int r = br - reach[i], c = bc - reach[i + 1];
                    int dr = r - er, dc = c - ec;
                    int wr = Math.Min(Math.Max(r, bR0), bR1) - r;
                    int wc = Math.Min(Math.Max(c, bC0), bC1) - c; // 到身体的间隙
                    if (Math.Abs(wr) > RAID_SEARCH || Math.Abs(wc) > RAID_SEARCH) continue;
                    if (!b.grid.InRect(r, c) || !RaidBoard(b, r, c) || !b.grid.CanStand(r, c, ranged) || b.IsReservedTile(r, c)) continue;
                    int t = r * Constants.COLS + c;
                    int p = path != null && b.grid.Tile(r, c).pass == "ALL" && (path.Contains(t) || body.Contains(t)) ? 0 : 1;
                    double d = Math.Max(Math.Abs(dr), Math.Abs(dc)) + 0.01 * (Math.Abs(dr) + Math.Abs(dc));
                    var o = Dir.LocalOrder(dr, dc, u.dir);
                    if (p < bp || (p == bp && (d < bd - 1e-9 || (Math.Abs(d - bd) <= 1e-9 && (!hasBo || Dir.LocalBefore(o, bo))))))
                    {
                        best = new List<int> { r, c };
                        bp = p; bd = d; bo = o; hasBo = true;
                    }
                }
            }
            return best;
        }

        /// <summary>突袭会跳过去的地面敌人（含只被隐匿挡住的那种）。</summary>
        static bool RaidGroundEnemy(Unit u, Unit e)
        {
            if (e == null || e.isFlying) return false;
            if (Targeting.CanTargetEnemy(u, e, new UnitProfile { canHitFly = false })) return true;
            if (!e.alive || e.hidden || !e.deployed || !Targeting.EnemyStealthed(e)) return false;
            var f = e.s.flags;
            if ((f.TryGetValue("untargetable", out var ut) && ut) || (f.TryGetValue("sleep", out var sl) && sl)) return false;
            var skip = u.profile?.skipEnemy;
            return !(skip != null && skip(e));
        }

        /// <summary>「范围内」的隐匿地面敌人（enemiesInKeys 不返回隐匿）。</summary>
        static bool RaidStealthInRange(Battle b, Unit u)
        {
            var keys = u.rangeKeySet ?? new HashSet<int>(u.rangeKeys ?? new List<int>());
            if (keys == null) return false;
            foreach (var e in b.Enemies)
                if (e.alive && Targeting.EnemyStealthed(e) && RaidGroundEnemy(u, e) && Body.BodyInRange(e, keys)) return true;
            return false;
        }

        /// <summary>跳候选：raidGroundEnemy 的地面敌人（自家场优先）。</summary>
        static List<Unit> RaidTargets(Battle b, Unit u, object pid, bool taunt = false)
        {
            var own = new List<Unit>();
            var other = new List<Unit>();
            foreach (var e in b.Enemies)
            {
                if (!RaidGroundEnemy(u, e)) continue;
                if (Equals(e.ownerId, pid)) own.Add(e); else other.Add(e);
            }
            var list = own.Count > 0 ? own : other;
            var dist = new Dictionary<Unit, double>();
            foreach (var e in list) dist[e] = Ai.RemainingDistance(b, e);
            list.Sort((a, c) =>
            {
                int k = taunt ? Num(c.s.taunt).CompareTo(Num(a.s.taunt)) : 0;
                if (k != 0) return k;
                int d = dist[a].CompareTo(dist[c]);
                if (d != 0) return d;
                return a.id.CompareTo(c.id);
            });
            return list;
        }

        /// <summary>轮询在排程阶段、格挡判定还没跑：先刷新接触。</summary>
        static void RaidRefreshContact(Battle b, Unit u)
        {
            foreach (var e in b.Enemies.ToList())
            {
                if (!e.alive || e.blockedBy != null || e.hidden) continue;
                if (Math.Abs(JsRound(e.y) - u.tileR) > 1 || Math.Abs(JsRound(e.x) - u.tileC) > 1) continue;
                b.CheckBlock(e);
            }
        }

        static void RaidPoll(Battle b, AddonState st)
        {
            var bb = st.bb[ID_RAID];
            double idle = Num(G(bb, "no_attack_duration"), 10);
            List<Unit> plain = null, taunted = null;
            foreach (var u in st.members[ID_RAID].ToList())
            {
                if (!ContentSupport.OnField(u) || !u.canAct) continue;
                bool revived = MemNum(u, "raidReviveSeq") == u.deploySeq && u.deploySeq != 0;
                if (revived)
                {
                    u.mem["raidReviveSeq"] = 0.0;
                    RaidRefreshContact(b, u);
                }
                if (revived && u.blocking.Any(e => e.alive && e.blockedBy == u)) continue;
                double since = Math.Max(u.lastAttackAt, Math.Max(u.deployedAt, MemNum(u, KEY_RAID, double.NegativeInfinity)));
                var sk = u.skill;
                bool deploySkillOn = sk != null && sk.active && (sk.kind == "passive" || sk.spType == "none");
                bool ready = sk != null && !sk.noSkill && ((sk.ready && !(sk.active && sk.isTimed)) || deploySkillOn);
                bool idleOk = b.time - since >= idle - 1e-9;
                if (!(revived || ready || idleOk)) continue;
                if (!revived && (b.EnemiesInKeys(u.rangeKeys ?? new List<int>(), u, u.profile).Count > 0 || RaidStealthInRange(b, u))) continue;
                List<Unit> list;
                if (revived)
                {
                    if (taunted == null) taunted = RaidTargets(b, u, st.pid, true);
                    list = taunted;
                }
                else
                {
                    if (plain == null) plain = RaidTargets(b, u, st.pid);
                    list = plain;
                }
                if (list.Count == 0) continue;
                var reach = RaidReach(u);
                for (int i = 0; i < list.Count && i < RAID_TARGETS; i++)
                {
                    var tile = RaidTile(b, u, list[i], reach);
                    if (tile == null) continue;
                    plain = taunted = null; // 撤退 / 再部署的处理可能改变敌人：下个成员重排
                    var res = RaidRedeploy(b, u, tile[0], tile[1]);
                    u.mem["raidReviveSeq"] = 0.0;
                    if (res == null) continue;
                    u.mem[KEY_RAID] = b.time; // 与 deployedAt 一起：待机时间从落点重新开始
                    if (res == "raid")
                    {
                        b.AddBuff(u, KitShared.M("key", KEY_RAID, "mods", st.raidMods));
                        ContentSupport.FxOn(b, "blink", u, KEY_RAID, "relocate", KitShared.M("target", (double)list[i].id));
                    }
                    break;
                }
            }
        }

        /// <summary>“保留技力立即再部署”：撤退后在 (r,c) 免费再部署并保留 SP。返回 "raid" / "home" / null。</summary>
        static string RaidRedeploy(Battle b, Unit u, int r, int c)
        {
            b.Retreat(u, "raid");
            if (u.alive) return null;
            if (b.Redeploy(u, true, new List<object> { (double)r, (double)c }, true)) return "raid";
            return b.Redeploy(u, true, null, true) ? "home" : null;
        }

        static double MemNum(Unit u, string key, double d = 0)
        {
            if (u?.mem != null && u.mem.TryGetValue(key, out var v) && v is double dv && Fin(dv)) return dv;
            return d;
        }

        // =================================================================================================================
        // install

        public static void Install(Battle b)
        {
            if (b?.players == null || b.players.Count == 0) return;
            BondsRegulation.InstallArcaneExtra(b);
            var states = new List<AddonState>();
            foreach (var p in b.players)
            {
                // Editor-defined bonds grant the active tier's bonus to members only.
                foreach (string id in ContentSupport.ActiveBondIds(b, p.playerId))
                {
                    if (!id.StartsWith("editorBond_", StringComparison.Ordinal)) continue;
                    var record = ContentSupport.BondRecord(b, id);
                    var bb = O(record, "bb");
                    string key = G(record, "editorStat") as string;
                    double value = Num(G(bb, "tier_" + (int)ContentSupport.BondTier(b, p.playerId, id)));
                    if (value <= 0 || !Fin(value)) continue;
                    var mods = ContentSupport.DirectMods(key == "atk" ? value : 0,
                        key == "def" ? value : 0, key == "max_hp" ? value : 0);
                    if (key == "attack_speed") mods["aspd"] = value;
                    if (mods.Count == 0) continue;
                    foreach (var unit in ContentSupport.PlayerOps(b, p.playerId))
                        if (ContentSupport.IsMember(b, unit, id))
                            ContentSupport.PassiveBuff(b, unit, "bond:" + id, mods);
                }
                var st = MakeState(b, p);
                if (st.tiers.Count > 0) states.Add(st);
            }
            if (states.Count == 0) return;
            var byPid = new Dictionary<string, AddonState>(StringComparer.Ordinal);
            foreach (var st in states)
            {
                byPid[PidKey(st.pid)] = st;
                ApplyPassives(b, st);
                ApplyStatic(b, st);
            }
            bool Has(string id, double tier = 1) => states.Any(st => (st.tiers.TryGetValue(id, out var t) ? t : 0) >= tier);

            // 实时层数
            if (states.Any(st => st.tiers.Keys.Any(id => LAYERED.Contains(id))))
            {
                b.On("layerGain", (c, _) =>
                {
                    string pid = Convert.ToString(G(c, "playerId"), System.Globalization.CultureInfo.InvariantCulture) ?? "";
                    string bondId = Convert.ToString(G(c, "bondId"), System.Globalization.CultureInfo.InvariantCulture) ?? "";
                    if (!byPid.TryGetValue(pid, out var st) || !st.tiers.ContainsKey(bondId)
                        || !LAYERED.Contains(bondId) || st.pending) return;
                    st.pending = true;
                    b.After(0, (_, __) =>
                    {
                        st.pending = false;
                        ApplyPassives(b, st);
                        if (st.tiers.ContainsKey(ID_SKILL)) UpdateAura(b, st);
                    });
                });
            }

            // 灵巧 光环（部署 / 死亡立即刷新，换位走廉价轮询）
            if (Has(ID_SKILL))
            {
                var aura = states.Where(st => st.tiers.ContainsKey(ID_SKILL)).ToList();
                void Refresh(object pid)
                {
                    foreach (var st in aura)
                        if (pid == null || Equals(st.pid, pid) || PidKey(st.pid) == PidKey(pid)) UpdateAura(b, st);
                }
                b.On("battleStart", (_, __) => Refresh(null));
                b.On("deploy", (c, _) =>
                {
                    if (G(c, "unit") is Unit u && u.kind == "op"
                        && byPid.TryGetValue(PidKey(u.ownerId), out var st) && st.tiers.ContainsKey(ID_SKILL)) Refresh(u.ownerId);
                });
                b.On("death", (c, _) =>
                {
                    if (G(c, "unit") is Unit u && u.kind == "op"
                        && byPid.TryGetValue(PidKey(u.ownerId), out var st) && st.tiers.ContainsKey(ID_SKILL)) Refresh(u.ownerId);
                });
                b.Every(AURA_POLL, (_, __) => Refresh(null));
            }

            // 突袭
            if (Has(ID_RAID))
            {
                var raid = states.Where(st => st.tiers.ContainsKey(ID_RAID) && st.members[ID_RAID].Count > 0).ToList();
                if (raid.Count > 0)
                {
                    b.On("deploy", (c, _) =>
                    {
                        if (!(G(c, "unit") is Unit u)) return;
                        bool initial = Json.Truthy(G(c, "initial"));
                        bool move = Json.Truthy(G(c, "move"));
                        // 只有「复活」：上一次离场是被击倒，且在复活计时前就回来了。
                        if (initial || move || u.removeReason != "killed" || !(u.respawnAt > b.time + 1e-9)) return;
                        if (raid.Any(st => st.members[ID_RAID].Contains(u))) u.mem["raidReviveSeq"] = (double)u.deploySeq;
                    });
                    b.Every(RAID_POLL, (_, __) =>
                    {
                        foreach (var st in raid) RaidPoll(b, st);
                    });
                }
            }

            // 迅捷
            if (Has(ID_SWIFT))
            {
                b.On("skillEnd", (c, _) =>
                {
                    if (!(G(c, "unit") is Unit u)) return;
                    if (u.kind != "op" || Convert.ToString(G(c, "reason")) == "death" || !u.alive || u.skill == null) return;
                    if (!byPid.TryGetValue(PidKey(u.ownerId), out var st) || !st.tiers.ContainsKey(ID_SWIFT)) return;
                    var bb = st.bb[ID_SWIFT];
                    double lv = L(b, st, ID_SWIFT);
                    double p = ProcChance(bb, lv);
                    double gained = 0;
                    if (st.members[ID_SWIFT].Contains(u) && b.Rng() < p) gained += u.skill.GainSp(Num(G(bb, "normal_sp")), "bond");
                    if (lv >= Num(G(bb, "power_bond_stack_cnt"), double.PositiveInfinity) && b.Rng() < p)
                        gained += u.skill.GainSp(Num(G(bb, "power_sp")), "bond");
                    if (gained > 0) ContentSupport.FxOn(b, "sp", u, "bond:swiftShip", "proc", KitShared.M("n", gained));
                });
            }

            // 独行（每次部署 +SP）/ 绝技（精锐的召唤物）
            if (Has(ID_SOLO) || Has(ID_SUNT, 2))
            {
                b.On("deploy", (c, _) =>
                {
                    if (!(G(c, "unit") is Unit u)) return;
                    if (u.kind != "op" && u.kind != "token") return;
                    if (!byPid.TryGetValue(PidKey(u.ownerId), out var st)) return;
                    if (u.kind == "op" && st.tiers.ContainsKey(ID_SOLO) && st.members[ID_SOLO].Contains(u) && u.skill != null)
                    {
                        double n = Num(G(st.bb[ID_SOLO], "sp"));
                        if (n > 0) u.skill.GainSp(n, "init");
                    }
                    if (u.kind == "token" && st.tiers.TryGetValue(ID_SUNT, out var suntTier) && suntTier >= 2
                        && ContentSupport.IsElite(u.ownerUnit)) SuntSpCost(u, st.bb[ID_SUNT]);
                });
            }

            // 不屈
            if (Has(ID_INDOM))
            {
                var INDOM_EXITS = new HashSet<string>(StringComparer.Ordinal) { "killed", "retreat", "merchant" };
                AddonState StOf(Unit u) => ContentSupport.IsGroundOp(u) && byPid.TryGetValue(PidKey(u.ownerId), out var s0) && s0.tiers.ContainsKey(ID_INDOM) ? s0 : null;
                b.On("death", (c, _) =>
                {
                    if (!(G(c, "unit") is Unit u)) return;
                    string reason = Convert.ToString(G(c, "reason")) ?? "";
                    bool banked = u.mem != null && Json.Truthy(u.mem.TryGetValue("indomFreeDeploy", out var bk) ? bk : null);
                    if (!INDOM_EXITS.Contains(reason) || !(StOf(u) != null || (banked && u.kind == "op"))) return;
                    var st = StOf(u);
                    var bb = st != null ? st.bb[ID_INDOM] : null;
                    if (st != null && reason == "killed" && st.tiers[ID_INDOM] >= 2)
                    {
                        double sp = Num(G(bb, "sp"));
                        if (sp > 0) foreach (var o in st.ops) if (ContentSupport.OnField(o) && o.skill != null) o.skill.GainSp(sp, "bond");
                    }
                    if (u.alive || u.removed || MemNum(u, ID_INDOM, double.NegativeInfinity) == b.time) return;
                    if (banked || (st != null && b.Rng() < ProcChance(bb, L(b, st, ID_INDOM))))
                    {
                        u.mem[ID_INDOM] = b.time;
                        if (b.Redeploy(u, true)) ContentSupport.FxOn(b, "revive", u, "bond:indomShip", "redeploy");
                    }
                }, 10);
                b.On("dollSwap", (c, _) =>
                {
                    if (!(G(c, "unit") is Unit u)) return;
                    var st = StOf(u);
                    if (st == null || !u.alive || Json.Truthy(u.mem.TryGetValue("indomFreeDeploy", out var bk) ? bk : null)) return;
                    if (b.Rng() < ProcChance(st.bb[ID_INDOM], L(b, st, ID_INDOM))) u.mem["indomFreeDeploy"] = true;
                });
                // 归零的是「下一次」部署，无论由什么带来
                b.On("deploy", (c, _) =>
                {
                    if (G(c, "unit") is Unit u && u.mem != null && Json.Truthy(u.mem.TryGetValue("indomFreeDeploy", out var bk) ? bk : null))
                        u.mem["indomFreeDeploy"] = false;
                });
            }

            // 坚守（2 档）分流 + 反伤，奥术易伤
            bool stead = Has(ID_STEAD, 2);
            bool arcane = Has(ID_ARCANE);
            if (stead)
            {
                b.On("hit", (c, _) =>
                {
                    var hc = (HitCtx)c;
                    var t = hc.target;
                    var dmg = hc.dmg;
                    if (t == null || t.side != "ally" || t.kind != "op" || dmg == null || dmg.cancel || dmg.steadShare || dmg.steadCut != 0
                        || dmg.tags.Contains("bond:stead:share") || dmg.type == "element") return;
                    if (!byPid.TryGetValue(PidKey(t.ownerId), out var st) || !st.tiers.TryGetValue(ID_STEAD, out var tier) || tier < 2
                        || st.members[ID_STEAD].Contains(t)) return;
                    if (!st.members[ID_STEAD].Any(ContentSupport.OnField)) return;
                    double ratio = Math.Max(0, Math.Min(1, Num(G(st.bb[ID_STEAD], "damage_resistance"))));
                    if (!(ratio > 0) || ratio >= 1) return;
                    // 两种分流都从「分流前」的伤害里取份额；受击者保留其余部分。
                    Damage.ApplyRedirectCut(dmg, ratio);
                    dmg.steadCut = ratio;
                }, -20);
            }
            if (stead || arcane)
            {
                b.On("damaged", (c, _) =>
                {
                    var dc = (DamagedCtx)c;
                    var t = dc.target;
                    var dmg = dc.dmg;
                    if (t == null || dmg == null) return;
                    if (t.side == "ally")
                    {
                        if (!stead || t.kind != "op") return;
                        if (!byPid.TryGetValue(PidKey(t.ownerId), out var st) || !st.tiers.TryGetValue(ID_STEAD, out var tier) || tier < 2) return;
                        if (dmg.steadCut != 0)
                        {
                            double ratio = dmg.steadCut;
                            dmg.steadCut = 0;
                            double share = Damage.RedirectShare(dc.amount, ratio, dmg.redirectCuts);
                            if (!(share > 0)) return;
                            var on = st.members[ID_STEAD].Where(ContentSupport.OnField).ToList();
                            // 份额已经减伤过、也带上了攻击者的倍率：无来源地结算（成员自己的承伤修正与护盾仍生效）
                            foreach (var m in on)
                            {
                                // 保留分流谱系，避免两种分流互相重复处理自己的输出
                                var tags = new List<string> { "bond:stead:share" };
                                if (dmg.tags.Contains("transfer")) tags.Add("transfer");
                                var d = b.MakeDamage(new Dictionary<string, object>(StringComparer.Ordinal)
                                {
                                    ["amount"] = share / on.Count, ["type"] = "true", ["canDodge"] = false, ["tags"] = tags,
                                });
                                d.steadShare = true;
                                b.DealDamage(null, m, d);
                            }
                            return;
                        }
                        // 流失不掷反伤；无来源伤害会消耗反伤机会，但打不到人
                        if (dmg.steadShare || dmg.steadThorn || dc.type == "element" || Damage.IsHpLoss(dmg)
                            || !st.members[ID_STEAD].Contains(t)) return;
                        var bb = st.bb[ID_STEAD];
                        double last = MemNum(t, STEAD_CD, double.NegativeInfinity);
                        if (b.time - last < Num(G(bb, "cd_duration")) - 1e-9) return;
                        t.mem[STEAD_CD] = b.time;
                        var src = dc.source;
                        if (src == null || src.side != "enemy" || !src.alive) return;
                        var dmg2 = b.MakeDamage(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["amount"] = Num(G(bb, "base_damage_value")) + Num(G(bb, "damage_value_per_stack")) * L(b, st, ID_STEAD),
                            ["type"] = "arts", ["canDodge"] = false, ["sourceless"] = true,
                        });
                        dmg2.steadThorn = true;
                        b.DealDamage(t, src, dmg2);
                        if (src.alive)
                            b.ApplyStatus(src, "fragile", new StatusOpts
                            {
                                duration = Num(G(bb, "weak[limit]"), 5),
                                value = Num(G(bb, "damage_scale"), 1) - 1,
                                source = t,
                            });
                        return;
                    }
                    if (!arcane || dc.type != "arts" || t.side != "enemy" || !t.alive) return;
                    var src2 = dc.source;
                    if (src2 == null || src2.kind != "op") return;
                    if (!byPid.TryGetValue(PidKey(src2.ownerId), out var st2) || !st2.tiers.ContainsKey(ID_ARCANE)
                        || !st2.members[ID_ARCANE].Contains(src2)) return;
                    var bb2 = st2.bb[ID_ARCANE];
                    // 规程的奥术没有 base_damage_scale：走 act3 rider（追加一次法术伤害）。
                    if (G(bb2, "base_damage_scale") == null)
                    {
                        BondsRegulation.ArcaneRider(b, dc, bb2);
                        return;
                    }
                    bool low = st2.tiers[ID_ARCANE] >= 2 && t.hpRatio < Num(G(bb2, "hp_ratio"));
                    // 每目标一个奥术实例，取最强（含双人场的两位玩家）
                    b.ApplyStrongest(t, KEY_ARCANE, Num(G(bb2, "weak_duration"), 3),
                        low ? st2.arcaneLowMul : st2.arcaneMul, ArcaneMods, src2);
                });
            }
        }
    }
}
