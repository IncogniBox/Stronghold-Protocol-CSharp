// Stronghold.Sim / Kits/TokenCore.cs
//
// 逐行移植自原工程 server/sim/content/tokens.js 的**核心 helper**（battle 级状态、owner 变体、倒计时、出现爆发、
// 再部署、绑定主人技能、找召唤格 / 生成召唤物）。各 token 的 kit 逐个另见 TokenKits.cs 与各 op kit。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>一层 3×3（含自身）与十字（含自身）的局部网格。</summary>
    public static class TokenCore
    {
        public static readonly List<object> GRID_3X3 = KitShared.L(
            KitShared.L(1.0, -1.0), KitShared.L(1.0, 0.0), KitShared.L(1.0, 1.0),
            KitShared.L(0.0, -1.0), KitShared.L(0.0, 0.0), KitShared.L(0.0, 1.0),
            KitShared.L(-1.0, -1.0), KitShared.L(-1.0, 0.0), KitShared.L(-1.0, 1.0));
        public static readonly List<object> GRID_PLUS = KitShared.L(
            KitShared.L(1.0, 0.0), KitShared.L(0.0, -1.0), KitShared.L(0.0, 0.0),
            KitShared.L(0.0, 1.0), KitShared.L(-1.0, 0.0));

        /// <summary>placed 技能召唤物的那一枚是否在战斗开始时也免费部署一次（PRTS 口径，playtest #6）。</summary>
        public const bool SKILL_SUMMON_START_DEPLOY = true;

        /// <summary>倒计时召唤物（不会受到攻击、到点离场）的 id 表。</summary>
        public static readonly HashSet<string> COUNTDOWN_SUMMONS = new HashSet<string>(StringComparer.Ordinal)
        {
            "token_10000_silent_healrb", "token_10006_vodfox_doll", "token_10017_skadi2_dedant",
            "token_10009_weedy_cannon", "token_10034_ray_sndbst", "token_10026_bgsnow_subbow", "token_10054_phatm2_encdool",
        };
        public const string COUNTDOWN_KEY = "token:countdown";

        public static readonly Dictionary<string, string> TOKEN_IDS = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["healDrone"] = "token_10000_silent_healrb",
            ["curseDoll"] = "token_10006_vodfox_doll",
            ["obelisk"] = "token_10011_beewax_oblisk",
            ["rosmonGear"] = "token_10012_rosmon_shield",
            ["duskDragon"] = "token_10015_dusk_drgn",
            ["seaborn"] = "token_10017_skadi2_dedant",
            ["radiantSword"] = "token_10019_nearl2_sword",
            ["paperDoll"] = "token_10022_kazema_shadow",
            ["wolfPack"] = "token_10028_vigil_wolf",
            ["manifold"] = "token_10030_mlyss_wtrman",
            ["champagne"] = "token_10031_swire2_gdtrap",
            ["ulpiaMarker"] = "token_10039_ulpia_block",
            ["goldenOath"] = "token_10040_siege2_vlion",
            ["catShield"] = "token_10041_cathy_catsld",
            ["deliveryTarget"] = "token_10056_angel2_target",
            ["eagle1"] = "token_10057_svash2_eagle1",
            ["eagle2"] = "token_10057_svash2_eagle2",
            ["eagle3"] = "token_10057_svash2_eagle3",
            ["iceTarget"] = "token_10058_sbell2_icetgt",
            ["yanyou"] = "enemy_9012_acloon",
            ["reserveMedic"] = "char_605_cmedic",
            ["touch"] = "char_613_acmedc",
        };

        static object G(object o, string k) => KitShared.Get(o, k);

        /// <summary>tokens.json 的某个 owner 变体叠上主人选中的技能 / 模组（bySkill / byModule）。</summary>
        public static Dictionary<string, object> WithLoadout(Dictionary<string, object> v, Dictionary<string, object> lo)
        {
            if (v == null || lo == null) return v;
            var outp = v;
            if (lo.TryGetValue("skillIndex", out var si) && si is double sid && sid == Math.Floor(sid)
                && KitShared.Get(KitShared.Get(v, "bySkill"), ((int)sid).ToString(System.Globalization.CultureInfo.InvariantCulture))
                    is Dictionary<string, object> bySkill)
            {
                outp = new Dictionary<string, object>(outp, StringComparer.Ordinal);
                foreach (var kv in bySkill) outp[kv.Key] = kv.Value;
            }
            if (KitShared.Get(lo, "moduleId") is string mid
                && KitShared.Get(KitShared.Get(v, "byModule"), mid) is Dictionary<string, object> byMod)
            {
                outp = new Dictionary<string, object>(outp, StringComparer.Ordinal);
                foreach (var kv in byMod) outp[kv.Key] = kv.Value;
            }
            return outp;
        }

        /// <summary>主人自己的 token 变体（棋子 id，或它的 `_a` 兄弟；自选棋子用 def.tokenOwner）叠加 loadout。</summary>
        public static Dictionary<string, object> OwnVariant(Dictionary<string, object> raw, Unit owner)
        {
            var vs = KitShared.Get(raw, "variants") as Dictionary<string, object>;
            string oid = owner != null && owner.def != null
                ? (KitShared.Get(owner.def, "tokenOwner") as string) ?? owner.defId : null;
            if (vs == null || oid == null) return null;
            var v = KitShared.Get(vs, oid) as Dictionary<string, object>;
            if (v == null && oid.EndsWith("_b", StringComparison.Ordinal))
                v = KitShared.Get(vs, oid.Substring(0, oid.Length - 2) + "_a") as Dictionary<string, object>;
            if (v == null) return null;
            var lo = KitShared.Get(owner.def, "loadout") as Dictionary<string, object>;
            double? pot = lo != null && lo.TryGetValue("potential", out var pv) && pv is double pd ? pd : (double?)null;
            return WithLoadout(Potential.AtPotential(v, pot), lo);
        }

        /// <summary>某个 token 单位在主人选中的技能 / 模组下的 variants 层（def 已经合过；这里读 normalize 丢掉的字段）。</summary>
        public static Dictionary<string, object> VariantOf(Unit unit)
        {
            var vs = KitShared.Get(KitShared.Get(unit.def, "raw"), "variants") as Dictionary<string, object>;
            if (vs == null) return null;
            return OwnVariant(KitShared.Get(unit.def, "raw") as Dictionary<string, object>, unit.ownerUnit)
                ?? vs.Values.OfType<Dictionary<string, object>>().FirstOrDefault();
        }

        /// <summary>def 上第一个带 `key` 的天赋。</summary>
        public static Dictionary<string, object> TalentWith(Dictionary<string, object> def, string key)
        {
            foreach (var t in KitShared.ListOf(def, "talents") ?? new List<object>())
                if (t is Dictionary<string, object> td && KitShared.Get(KitShared.Obj(td, "bb"), key) != null) return td;
            return null;
        }
        public static Dictionary<string, object> TalentBb(Dictionary<string, object> def, string key)
            => KitShared.Obj(TalentWith(def, key), "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);

        /// <summary>召唤师的攻击力（召唤物技能里的「相当于攻击力…%」是召唤师的）；没有主人时用自己的。</summary>
        public static double OwnerAtk(Unit u)
            => u.ownerUnit != null && u.ownerUnit.s != null ? u.ownerUnit.s.atk : u.s.atk;
        public static Unit OwnerOf(Unit u)
            => u.ownerUnit != null && u.ownerUnit.side == "ally" ? u.ownerUnit : null;

        /// <summary>
        /// 召唤师跑的是手写 kit（content/kits）：它与主人耦合的效果（主人驱动、复制、再部署、主人技能加成）由 kit 负责；
        /// token kit 只保留它自身的规则。延迟判定（场上 token 可能先于主人的 kit 解析）。
        /// </summary>
        public static bool Managed(Unit u)
        {
            var ok = u.ownerUnit != null ? u.ownerUnit.kit : null;
            return ok != null && !Json.Truthy(KitShared.Get(ok, "generic"));
        }

        public static string BaseKey(string id) => id != null && (id.EndsWith("_a", StringComparison.Ordinal) || id.EndsWith("_b", StringComparison.Ordinal))
            ? id.Substring(0, id.Length - 2) : (id ?? "");

        public static void OnDeploy(Battle battle, Unit unit, Action<Dictionary<string, object>> fn, double priority = 0)
        {
            battle.On("deploy", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                if (ReferenceEquals(KitShared.Get(c, "unit"), unit)) fn(c);
            }, priority, unit);
        }

        public static void Untargetable(Battle battle, Unit unit)
        {
            battle.AddBuff(unit, KitShared.M("key", "trait:untargetable",
                "flags", KitShared.M("untargetable", true), "persist", true, "allowDead", true));
        }

        /// <summary>倒计时召唤物的存活条开始（无敌 + 禁疗）；不是倒计时召唤物时不动它（false）。</summary>
        public static bool StartCountdown(Battle battle, Unit unit, double seconds)
        {
            if (unit == null || !COUNTDOWN_SUMMONS.Contains(unit.defId) || !(seconds > 0)) return false;
            unit.countdown = KitShared.M("from", battle.time, "until", battle.time + seconds);
            if (unit.FindBuff(COUNTDOWN_KEY) == null)
                battle.AddBuff(unit, KitShared.M("key", COUNTDOWN_KEY,
                    "flags", KitShared.M("invulnerable", true, "noHeal", true, "healFree", true),
                    "persist", true, "allowDead", true));
            return true;
        }

        /// <summary>这次部署 `seconds` 后撤掉它（只限同一次部署）；倒计时召唤物的条随之跑。</summary>
        public static void ScheduleLifetime(Battle battle, Unit unit, double seconds)
        {
            if (!(seconds > 0)) return;
            StartCountdown(battle, unit, seconds);
            int seq = unit.deploySeq;
            unit.mem["expiresAt"] = battle.time + seconds;
            battle.After(seconds, (b, __) =>
            {
                if (unit.alive && unit.deploySeq == seq) b.Retreat(unit, "expired", true);
            }, unit);
        }

        /// <summary>身体落在任一绝对格上的可见敌人（光环 / 爆发也能打到隐匿的）。</summary>
        public static List<Unit> EnemiesOnKeys(Battle battle, IEnumerable<int> keys)
        {
            var set = keys as HashSet<int> ?? new HashSet<int>(keys);
            var outp = new List<Unit>();
            foreach (var e in battle.enemies)
                if (e.alive && !e.hidden && Body.BodyInRange(e, set)) outp.Add(e);
            return outp;
        }

        /// <summary>出现爆发：局部网格上的敌人吃伤害（可选）并吃状态（可选）；可对空。返回受害者。</summary>
        public static List<Unit> Burst(Battle battle, Unit unit, object grid, double amount = 0, string type = "phys",
            double stun = 0, int hits = 1, Unit source = null, string fx = "summonBurst")
        {
            var keys = Targeting.AbsoluteRangeKeys(grid ?? GRID_3X3, unit.tileR, unit.tileC, unit.dir, 0);
            var victims = EnemiesOnKeys(battle, keys);
            var src = source ?? unit;
            foreach (var e in victims)
            {
                for (int i = 0; i < hits && e.alive && amount > 0; i++)
                    battle.DealDamage(src, e, battle.MakeDamage(KitShared.M("amount", amount, "type", type,
                        "isSkill", true, "canDodge", false, "tags", KitShared.Tags("summon", "burst"))));
                if (stun > 0 && e.alive)
                    battle.ApplyStatus(e, "stun", new StatusOpts { duration = stun, source = src });
            }
            battle.Fx(fx, KitShared.M("x", unit.x, "y", unit.y, "id", (double)unit.id, "token", unit.defId, "n", (double)victims.Count));
            return victims;
        }

        /// <summary>
        /// 可放置的 token 被击倒后（可选在到期后）像干员一样再部署：`delay` 秒后在自己的格子，付它的 DP 费用。
        /// token 否则会被引擎永久移除 —— 这里保留那一枚（removed = false），hook 存活且 redeploy 接受它。
        /// </summary>
        public static void EnableRespawn(Battle battle, Unit unit, Func<Unit, double> delay, bool onExpire = false,
            bool unlessManaged = false, Func<bool> requireOwner = null)
        {
            battle.On("death", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                if (!ReferenceEquals(KitShared.Get(c, "unit"), unit) || battle.finished
                    || (unit.mem.TryGetValue("isClone", out var cl) && Json.Truthy(cl))
                    || (unlessManaged && Managed(unit))) return;
                if (unit.mem.TryGetValue("replaced", out var rp) && Json.Truthy(rp)) { unit.mem["replaced"] = false; return; }
                string r = KitShared.Get(c, "reason") as string;
                if (!(r == "killed" || (onExpire && r == "expired"))) return;
                double d = delay != null ? delay(unit) : -1;
                if (!(d >= 0)) return;
                unit.removed = false;
                unit.mem["respawnAt"] = battle.time + d;
                battle.Every(0.25, (b, sched) =>
                {
                    if (unit.alive || unit.removed) { sched.Cancel(); return; }
                    if (requireOwner != null && requireOwner()
                        && !(unit.ownerUnit != null && unit.ownerUnit.alive)) { sched.Cancel(); return; }
                    if (b.time + 1e-9 < KitShared.Num(unit.mem.TryGetValue("respawnAt", out var ra) ? ra : null, 0)) return;
                    if (b.Redeploy(unit, false)) sched.Cancel();
                }, unit);
            }, -10, unit);
        }

        /// <summary>寿命绑定在主人正在跑的限时技能上（那次施放结束它就走）。</summary>
        public static void BindToOwnerSkill(Battle battle, Unit unit)
        {
            OnDeploy(battle, unit, _ =>
            {
                var o = OwnerOf(unit);
                unit.mem["boundActivation"] = o != null && o.skill != null && o.skill.active && o.skill.isTimed
                    ? (object)o.skill.activations : null;
            });
            battle.On("skillEnd", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                if (!unit.alive || !ReferenceEquals(KitShared.Get(c, "unit"), unit.ownerUnit)
                    || !(unit.mem.TryGetValue("boundActivation", out var ba) && ba != null)) return;
                if (KitShared.Get(c, "skill") is SkillRuntime sk && KitShared.Num(ba, double.NaN) == sk.activations)
                    battle.Retreat(unit, "expired", true);
            }, 0, unit);
        }

        /// <summary>召唤物可以站的格子：场内、没人、也不是尚未部署 / 等待再部署的棋子家的格子。</summary>
        public static bool TileFree(Battle battle, int r, int c)
            => battle.grid.InRect(r, c) && !battle.IsReservedTile(r, c);

        static Unit MostAdvancedEnemy(Battle battle)
        {
            Unit best = null;
            double bd = double.PositiveInfinity;
            foreach (var e in battle.enemies)
            {
                if (!e.alive || e.hidden) continue;
                double d = Ai.RemainingDistance(battle, e);
                if (d < bd - 1e-9 || (Math.Abs(d - bd) <= 1e-9 && best != null && e.spawnSeq < best.spawnSeq))
                { bd = d; best = e; }
            }
            return best;
        }

        static int CountNear(List<Unit> list, int r, int c, int rad = 1)
        {
            int n = 0;
            foreach (var u in list)
                if (Math.Abs((int)Math.Floor(u.y + 0.5) - r) <= rad && Math.Abs((int)Math.Floor(u.x + 0.5) - c) <= rad) n++;
            return n;
        }

        /// <summary>
        /// 给 `owner` 找一个召唤格（没有返回 null）。placement：ally / enemy / melee / adjacent / plus / path / near。
        /// </summary>
        public static int[] FindSummonTile(Battle battle, Unit owner, string placement = "melee",
            Dictionary<string, object> opts = null)
        {
            if (owner == null) return null;
            opts = opts ?? new Dictionary<string, object>(StringComparer.Ordinal);
            List<int> keys;
            if (placement == "adjacent") keys = Targeting.AbsoluteRangeKeys(GRID_3X3, owner.tileR, owner.tileC, owner.dir, 0);
            else if (placement == "plus") keys = Targeting.AbsoluteRangeKeys(GRID_PLUS, owner.tileR, owner.tileC, owner.dir, 0);
            else if (KitShared.Get(opts, "grid") is object g) keys = Targeting.AbsoluteRangeKeys(g, owner.tileR, owner.tileC, owner.dir, 0);
            else keys = owner.rangeKeys ?? new List<int>();
            bool melee = opts.TryGetValue("melee", out var mv) && mv is bool mb ? mb
                : placement == "melee" || placement == "adjacent" || placement == "plus";
            var enemies = battle.enemies.Where(e => e.alive && !e.hidden).ToList();
            object at = KitShared.Get(opts, "at");
            Unit focus = at == null ? (MostAdvancedEnemy(battle) ?? owner) : null;
            double fx = focus != null ? focus.x : (at is Dictionary<string, object> atd ? KitShared.Num(KitShared.Get(atd, "x"), owner.x) : owner.x);
            double fy = focus != null ? focus.y : (at is Dictionary<string, object> atd2 ? KitShared.Num(KitShared.Get(atd2, "y"), owner.y) : owner.y);
            List<Unit> injured = null;
            if (placement == "ally")
                injured = battle.AlliesFor(owner, owner.ownerId)
                    .Where(a => a.hp < a.s.maxHp - 1e-6
                        && !(a.s.flags.TryGetValue("noHeal", out var nh) && nh) && !(a.profile != null && a.profile.noHeal)).ToList();
            int[] best = null;
            double[] bestS = null;
            foreach (var k in keys)
            {
                int r = k / Constants.COLS, c = k % Constants.COLS;
                if (!TileFree(battle, r, c)) continue;
                if (!battle.grid.CanStand(r, c, !melee)) continue;
                double gp = battle.grid.GroundPassable(r, c, true) ? 1 : 0;
                if (placement == "path" && gp == 0) continue;
                double cover = 0;
                if (placement == "enemy" || placement == "melee") cover = CountNear(enemies, r, c, 1);
                else if (placement == "ally") cover = CountNear(injured ?? new List<Unit>(), r, c, 1);
                double d = placement == "ally"
                    ? DetMath.Hypot(c - owner.x, r - owner.y)
                    : DetMath.Hypot(c - fx, r - fy);
                var lo = Dir.LocalOrder(r - owner.tileR, c - owner.tileC, owner.dir);
                double[] s =
                {
                    -cover, placement == "ally" || placement == "enemy" || placement == "near" ? 0 : -gp, d, lo.r, lo.c,
                };
                bool less = bestS == null;
                if (!less)
                    for (int i = 0; i < s.Length; i++)
                    {
                        if (s[i] < bestS[i] - 1e-9) { less = true; break; }
                        if (s[i] > bestS[i] + 1e-9) break;
                    }
                if (less) { best = new[] { r, c }; bestS = s; }
            }
            return best;
        }

        /// <summary>用 findSummonTile 选格并生成 `tokenId`；返回 token 或 null。</summary>
        public static Unit SummonToken(Battle battle, Unit owner, string tokenId, string placement = "melee",
            Dictionary<string, object> opts = null)
        {
            opts = opts ?? new Dictionary<string, object>(StringComparer.Ordinal);
            int[] tile = KitShared.Get(opts, "tile") as int[] ?? FindSummonTile(battle, owner, placement, opts);
            if (tile == null) return null;
            return battle.SpawnToken(owner, tokenId, tile[0], tile[1],
                KitShared.Get(opts, "spawn") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal));
        }
    }
}
