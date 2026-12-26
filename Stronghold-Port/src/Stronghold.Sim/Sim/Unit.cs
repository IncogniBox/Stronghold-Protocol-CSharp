// Stronghold.Sim / Unit.cs
//
// 逐行移植自原工程 server/sim/units.js（单位模型与属性聚合）。
//   ATK/DEF/maxHp = (base + Σflat) × (1 + Σpct) × Πmul
//   res = clamp(...); aspd = clamp(base+Σaspd, 20, 600); interval = bat × 100 / aspd
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    /// <summary>技能运行时的最小读数（Battle 的 SkillRuntime 之后实现它）。</summary>
    public interface ISkillState
    {
        bool active { get; }
        string kind { get; }
        double spCost { get; }
        double sp { get; }
        double spTotal { get; }
        void SetSpTotal(double total);
        bool isTimed { get; }
        bool noSkill { get; }
    }

    /// <summary>职业 / 攻击档案（targeting / skills / ai 用到的最小面）。</summary>
    public sealed class UnitProfile
    {
        public string dmgType;
        public bool hitSleep;
        public bool noHeal;
        public Func<Unit, Unit, bool> healThrough;
        /// <summary>0.4 professions.js：收割者/武者输出治疗的资格过滤（kit trait 可覆盖，如隐德来希排除 BUFF）。</summary>
        public Func<DamageInfo, bool> selfHealFilter;
        // ---- targeting.js ----
        public bool canHitFly;
        public bool dollHitsFly;
        public bool groundOnly;
        public bool blockFree;
        /// <summary>索敌与攻击始终用格子判定（targeting.js，谬因）。</summary>
        public bool rangeTiles;
        public Func<Unit, bool> skipEnemy;
        // ---- skills.js ----
        public bool noAttack;
        public bool noAttackUnlessSkill;
        public bool fortress;
        public bool blockFly;
        public HealInfo heal;
        // ---- ai.js ----
        public bool isSkill;
        public bool allInRange;
        public bool rangeAoe;
        public bool hitAllBlocked;
        public bool fortressMeleeSplash;
        public string priority;
        public double maxTargets;
        public double? atkScale;
        public double? healScale;
        public string attack;
        public string projectile;
        public double splashRadius;
        public double splashScale = 1;
        public bool splashOthersOnly;
        public bool splashHitsFly;
        public double hits = 1;
        public Func<IAiBattle, Unit, AttackInfo, double> hitsFn;
        public double hitDmgMul;
        public object dmgMul;                 // double 或 Func<IAiBattle,Unit,Unit,double>
        public Func<IAiBattle, Unit, Unit, double> funnelMul;
        public double funnelBodyHits = 1;   // JS 侧缺省 undefined（≠0 → 附带本体一击），C# 用 1 对齐
        public List<string> tags;
        public ChainSpec chain;
        public HitStatusSpec onHitStatus;
        public Func<IAiBattle, Unit, Unit, AttackHitCtx, object> onEachHit;
        public Func<IAiBattle, Unit, Unit, AfterHitCtx, object> afterHit;
        public Func<IAiBattle, Unit, List<Unit>, object> afterAttack;
        // An exclusive target for this attacker only. Null keeps normal targeting.
        public Func<Unit> exclusiveTarget;
        public Func<Unit, bool> canTarget;
        public Func<IAiBattle, Unit, bool> canAttackFn;        public Func<IAiBattle, Unit, bool> storeEnergy;
        public bool? melee;
        public bool? attackMoves;
        public bool deferHit;
        public string shot;
        public Func<IAiBattle, Unit, double> releaseEnergy;
        public Func<BoomerangCtx, bool> boomerangOnward;
        public bool _fortressMelee;
        // skill attack overrides
        public double skillDmgMul = 1;
        public Func<SkillHitCtx, object> skillOnHit;
        public Func<SkillHitCtx, object> skillOnEachHit;

        // ---- professions.js ----
        /// <summary>子职业 id（profile.sub）。</summary>
        public string sub;
        /// <summary>profile.install 的安装器名（对拍 / 诊断用；未落地的安装器只有名字）。</summary>
        public string installName;
        /// <summary>profile.install（每单位一次，players.js 的 _setupUnit 调用）。</summary>
        public Action<Battle, Unit> install;
        /// <summary>回环射手：投掷物是回旋镖（resolveProfile 会把 ranged 的 projectile 改成 boomerang）。</summary>
        public bool boomerang;
        /// <summary>傀儡师 kit trait：&lt;替身&gt; 不普通攻击也不放技能。</summary>
        public bool dollNoAttack;
        // TUNE[sub] 的调参（null = 该子职业没有这一项）
        public double? flyScale, shockScale, shockTimes, ammoMax, ammoScale, frontScale, storeMax, guardDef, guardRes;
        public double? healRatio, selfHeal, auraRatio, rampMax, rampTime, rampInit, rangedScale, unblockedScale;
        public double? reinforceScale, dollDuration, hpDrain, merchantInterval, merchantCost, dodge, dpOnKill;
        /// <summary>reaperrange 的 frontGrid（def.raw.trait.rangeGrid）。</summary>
        public object frontGrid;
        public FunnelSpec funnel;

        public UnitProfile Clone()
        {
            var p = (UnitProfile)MemberwiseClone();
            p.tags = tags != null ? new List<string>(tags) : null;
            return p;
        }
    }

    /// <summary>profile.heal（治疗型职业的补充信息）。</summary>
    public sealed class HealInfo
    {
        public string mode;
        public double? count;
        public double? falloff;
        public double? hpAtMost;
        public double elementHealRatio;
        public double? farMul;
        public double? nearDist;
    }

    /// <summary>profile.funnel（驭械术师：无人机伤害爬升 init → +delta/次，上限 max）。</summary>
    public sealed class FunnelSpec
    {
        public double init = 0.2, delta = 0.15, max = 1.1;
    }

    /// <summary>聚合后的属性（units.js 的 _s）。</summary>
    public sealed class UnitStats
    {
        public double maxHp, atk, def, res, aspd, bat, interval, blockCnt, moveSpeed, rangeExtend, blockRadiusScale;
        public double baseRangeExtend, massLevel, maxTargets, taunt, dodgePhys, dodgeArts, defIgnoreFlat, defIgnorePct;
        /// <summary>`units.js artsAttackAddition`：0.4 的「目标受到的 arts 伤害追加」（Logos 标记等）。</summary>
        public double artsAttackAddition;
        public double resIgnoreFlat, resIgnorePct, dmgDealtMul, physDealtMul, artsDealtMul, dmgTakenMul, physTakenMul;
        public double artsTakenMul, trueTakenMul, elemTakenMul, elementalTakenMul, healingDealtMul, healingTakenMul;
        public double atkScaleMul, spRecovery, spCostFlat, redeployMul, hpRegen, shield;
        /// <summary>`units.js costMul`（0.4 的部署费用倍率）。</summary>
        public double costMul;
        public Dictionary<string, bool> flags = new Dictionary<string, bool>(StringComparer.Ordinal);
    }

    /// <summary>战绩（units.js 的 stats）。</summary>
    public sealed class UnitScore
    {
        public double dmg, kills, heal, taken, attacks, elem;
    }

    /// <summary>跨部署持久字段（units.js 的 persist）。</summary>
    public sealed class UnitPersist
    {
        public double redeployMul = 1;
        public double freeRedeploys;
    }

    /// <summary>构造参数（units.js 的 init）。</summary>
    public sealed class UnitInit
    {
        public int id;
        public string side, kind;
        public Dictionary<string, object> def;
        public string defId, name;
        public object ownerId, uid;
        public string skin;
        public Unit ownerUnit;
        public double x, y;
        public int? tileR, tileC;
        public string dir;
        public double? facing;
        public Dictionary<string, double> baseStats;
        public string motion;
        public List<string> tags;
    }

    public sealed class Unit : IBodyUnit
    {
        static readonly Dictionary<string, double> NO_MUL = new Dictionary<string, double> { ["atk"] = 1, ["def"] = 1, ["hp"] = 1 };

        public Dictionary<string, object> def;
        public object player;
        public Unit ownerUnit;
        public object kit;
        public UnitProfile profile;
        public SkillRuntime skill;
        public List<int> rangeKeys;
        public List<int> baseRangeKeys;
        public HashSet<int> rangeKeySet;
        /// <summary>内容追加的额外可打格（queries.js setExtraRange）。</summary>
        public List<int> extraRangeKeys;
        /// <summary>详情卡显示的相对范围格（queries.js _refreshRange）。</summary>
        public object liveRangeGrid;
        /// <summary>上次构建范围时的 rangeExtend / baseRangeExtend（rangeChanged）。</summary>
        public double? _rangeExtend, _baseExtend;
        public double skillAnimUntil = double.NegativeInfinity;
        public Route route;
        public object bossPool;
        public Unit blockedBy;
        public List<Unit> blocking = new List<Unit>();
        public double? blockWeight;
        public object carry;
        /// <summary>def.rangeGrid（_makeAlly 从 def 抄来；Battle 的 queries 用它算范围）。</summary>
        public object rangeGrid;
        /// <summary>PlayerBattleInput 带的道具列表（_createAllyFromInput）。</summary>
        public List<object> items = new List<object>();
        /// <summary>PlayerBattleInput 的 `itemProgress`（展示用计数器；0.4 players.js 逐条复制）。</summary>
        public List<object> itemProgress;
        /// <summary>源石辅助仪继承装备在 items 中的起始下标（-1 = 无继承装备）。</summary>
        public int deviceInheritedStart = -1;
        /// <summary>源石辅助仪继承装备的加成比例（0 = 仅基础继承）。</summary>
        public double deviceInheritedRatio;
        /// <summary>引擎级逐棋子数据（PlayerBattleInput `pieceData`）。</summary>
        public Dictionary<string, object> pieceData;
        /// <summary>profile.install 只装一次（_setupUnit）。</summary>
        public bool _profInstalled;
        /// <summary>content/traitMods.js 的特性攻击速度规则已装过。</summary>
        public bool _traitAspdInstalled;
        /// <summary>站在地面格上（deploy.js / tiles.js 按 `grid.isLow` 写；阻挡地面敌人的前提）。</summary>
        public bool ground;
        /// <summary>自然回血的累积器（status.js _tickBuffs）。</summary>
        public double _regenAcc;
        public Dictionary<string, object> mem = new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> trait = new Dictionary<string, object>(StringComparer.Ordinal);
        // ---- ai.js ----
        public bool swing;
        public List<Unit> swingTargets;
        public double unbalanceUntil = double.NegativeInfinity;
        public double atkStandUntil = double.NegativeInfinity;
        public double pauseUntil = double.NegativeInfinity;
        public double skillBusyUntil = double.NaN;
        public double spawnX = double.NaN, spawnY = double.NaN;

        public int id;
        public string side, kind;
        public string defId, name;
        public object ownerId;
        public object uid;
        public string skin;
        public double x, y;
        public int tileR, tileC, homeR, homeC;
        public int[] body;
        public string dir;

        public Dictionary<string, double> @base = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["maxHp"] = 1, ["atk"] = 0, ["def"] = 0, ["res"] = 0, ["aspd"] = 100, ["bat"] = 1, ["blockCnt"] = 0,
            ["moveSpeed"] = 0, ["spRecovery"] = 1, ["tauntLevel"] = 0, ["massLevel"] = 0, ["hpRecoveryPerSec"] = 0,
            ["cost"] = 0, ["respawnTime"] = 0, ["rangeRadius"] = 0,
        };

        public List<Buff> buffs = new List<Buff>();
        public bool _dirty = true;
        UnitStats _s;
        /// <summary>0.4 units.js `_rateDirty`：本次重算发现攻击间隔变化（step 的 rate 阶段据此发 `rate` 事件）。</summary>
        public bool _rateDirty;
        /// <summary>0.4 events.js `u._rateSent`（`undefined` = 还没发过；unitInfo 用首个 `atkInterval` 播种）。</summary>
        public double? _rateSent;
        /// <summary>0.4 snapshot.js `moteView`：内容（4_25 过往尘埃）挂的微尘环计数函数；非该内容为 null。</summary>
        public Func<double[]> moteRing;
        public double hp;
        public bool alive = true, deployed, removed;
        public bool _ebMulti;
        public string motion = "GROUND";
        public double atkCd, lastAttackAt = double.NegativeInfinity, lastHitAt = double.NegativeInfinity;
        public double deployedAt = double.NegativeInfinity, deathAt = double.NegativeInfinity, respawnAt = double.PositiveInfinity;
        public int deploySeq, aggroSeq, spawnSeq;
        public Dictionary<string, double> elem = new Dictionary<string, double>(StringComparer.Ordinal)
        { ["burn"] = 0, ["neural"] = 0, ["necrosis"] = 0, ["apoptosis"] = 0, ["erosion"] = 0 };
        public Dictionary<string, bool> burstPending;
        public HashSet<string> tags = new HashSet<string>(StringComparer.Ordinal);
        public object countdown;
        public Func<double> negFill;
        public bool downAtHome;
        public UnitScore stats = new UnitScore();
        public bool hidden, moving;
        public string form;
        public double anim;
        public UnitPersist persist = new UnitPersist();
        public bool isBoss, inTotal;
        /// <summary>deploy.js：移场结算进行中（技能的 onEnd 不许借此再部署）。</summary>
        public bool _removing;
        /// <summary>'killed' | 'retreat' | 'expired' | 'leak' | 'merchant' | 'raid' …</summary>
        public string removeReason;
        /// <summary>装置留下的地面障碍（deploy/relocate 会 setObstacle）。</summary>
        public bool obstacle;
        public string obstacleKind;
        /// <summary>计入 total / killed / 完美作战。</summary>
        public bool counted;
        /// <summary>spawnEnemy 的倍率（快照 / 漏怪记录用）。</summary>
        public Dictionary<string, object> mods;
        public double lpr = 1;
        public object sourcePlayerId;
        public object tag;
        /// <summary>联防场地运行期自己出现的敌人（不是漏怪者送进来的）：不计费。</summary>
        public bool uniteRuntime;
        /// <summary>悬赏（{coins, ownerPlayerId}）。</summary>
        public Dictionary<string, object> bounty;
        /// <summary>ai.js attackStand 的显示元数据。</summary>
        public double atkStandCutAt = double.NegativeInfinity;
        /// <summary>content 标记的召唤物棋子：开战不自动部署（lifecycle.start）。</summary>
        public bool deferDeploy;
        /// <summary>规程 指令 提高的每场层数上限（garrison makeInstance 读）。</summary>
        public double commandLayerCapBonus;
        /// <summary>规程 指令 的预备干员：它替代的那名干员的 uid（置位时 deferDeploy，击倒后原地顶替）。</summary>
        public object commandReserveFor;
        /// <summary>策略「美梦成真」：本场攻击同时伤害身前一格的敌我单位。</summary>
        public bool stardustSplash;
        public double? cultivate;
        public (double atk, double def, double hp)? cultMul;

        public Unit(UnitInit init)
        {
            id = init.id;
            side = init.side;
            kind = init.kind;
            def = init.def;
            defId = init.defId ?? (init.def != null && init.def.TryGetValue("id", out var dv) ? Convert.ToString(dv, System.Globalization.CultureInfo.InvariantCulture) : null) ?? "unknown";
            name = init.name ?? (init.def != null && init.def.TryGetValue("name", out var nv) ? Convert.ToString(nv, System.Globalization.CultureInfo.InvariantCulture) : null) ?? defId;
            ownerId = init.ownerId;
            uid = init.uid;
            skin = init.skin;
            ownerUnit = init.ownerUnit;
            x = init.x;
            y = init.y;
            tileR = init.tileR ?? (int)Math.Floor(y + 0.5);
            tileC = init.tileC ?? (int)Math.Floor(x + 0.5);
            homeR = tileR;
            homeC = tileC;
            dir = init.dir != null ? Dir.Norm(init.dir) : init.facing.HasValue ? Dir.Norm(init.facing.Value) : Dir.DEFAULT;
            if (init.baseStats != null) foreach (var kv in init.baseStats) @base[kv.Key] = kv.Value;
            hp = @base["maxHp"];
            motion = init.motion ?? "GROUND";
            if (init.tags != null) foreach (var t in init.tags) tags.Add(t);
        }

        public void MarkDirty() => _dirty = true;

        public int facing => dir == "LEFT" ? -1 : 1;

        public Cell fwd => Dir.Vec(dir);

        /// <summary>属性聚合（惰性）。</summary>
        public UnitStats s
        {
            get { if (_dirty) Recalc(); return _s; }
        }

        /// <summary>不触发重算的当前聚合值（damage.js 的 peekStats：只为闪避分类读旧值）。</summary>
        internal UnitStats _sForPeek => _s;

        public double maxHp => s.maxHp;
        public double atk => s.atk;

        static double Fin(double v, double d) => double.IsNaN(v) || double.IsInfinity(v) ? d : v;
        static double JsRound(double v) => Math.Floor(v + 0.5);

        void Recalc()
        {
            double prevMax = _s != null ? _s.maxHp : @base["maxHp"];
            var agg = Buffs.AggregateMods(buffs);
            double A(string k) => agg.add.TryGetValue(k, out var v) ? v : 0;
            double M(string k) => agg.mul.TryGetValue(k, out var v) ? v : 1;
            var b = @base;
            double cmAtk = cultMul?.atk ?? 1, cmDef = cultMul?.def ?? 1, cmHp = cultMul?.hp ?? 1;
            double bHp = Fin(b["maxHp"], 1) > 0 ? Fin(b["maxHp"], 1) : 1;
            double maxHp = Math.Max(1, Fin((bHp + A("hpFlat")) * Math.Max(0, 1 + A("hpPct")) * M("hpMul") * cmHp, bHp));
            double atk = Math.Max(0, Fin(((b["atk"] + A("atkFlat")) * Math.Max(0, 1 + A("atkPct")) + A("atkFinal")) * M("atkMul") * cmAtk, Fin(b["atk"], 0)));
            double def = Math.Max(0, Fin((b["def"] + A("defFlat")) * Math.Max(0, 1 + A("defPct")) * M("defMul") * cmDef, Fin(b["def"], 0)));
            double res = Clamp(Fin((b["res"] + A("resFlat")) * M("resMul"), Fin(b["res"], 0)), 0, 100);
            double aspd = Clamp(Fin(b["aspd"] + A("aspd"), 100), Constants.ASPD_MIN, Constants.ASPD_MAX);
            double bBat = Fin(b["bat"], 1) > 0 ? Fin(b["bat"], 1) : 1;
            double bat = Fin(bBat * Math.Max(0.1, 1 + A("batPct")), bBat);
            double floorSpeed = mem.TryGetValue("moveSpeedFloor", out var mf) ? SimData.Num(mf, 0) : 0;

            var outp = new UnitStats
            {
                maxHp = maxHp, atk = atk, def = def, res = res, aspd = aspd, bat = bat,
                interval = (bat * 100) / aspd,
                blockCnt = Math.Max(0, Fin(JsRound(b["blockCnt"] + A("blockCnt")), 0)),
                moveSpeed = Math.Max(floorSpeed, Fin((b["moveSpeed"] + A("moveFlat")) * M("moveMul"), Fin(b["moveSpeed"], 0))),
                rangeExtend = Math.Max(0, JsRound(A("rangeExtend"))),
                blockRadiusScale = Math.Max(0, Fin(A("blockRadiusScale"), 0)),
                baseRangeExtend = Math.Max(0, Fin(JsRound(agg.permRangeExtend), 0)),
                massLevel = Math.Max(0, Fin(Fin(b["massLevel"], 0) + A("massFlat"), 0)),
                maxTargets = A("maxTargets"),
                taunt = (double.IsNaN(b["tauntLevel"]) || double.IsInfinity(b["tauntLevel"]) ? 0 : b["tauntLevel"]) + A("taunt")
                        + (agg.flags.TryGetValue("taunt", out var tf) && tf ? 1 : 0),
                dodgePhys = Clamp(A("dodgePhys"), 0, 1),
                dodgeArts = Clamp(A("dodgeArts"), 0, 1),
                artsAttackAddition = A("artsAttackAddition"),
                defIgnoreFlat = A("defIgnoreFlat"),
                defIgnorePct = Clamp(A("defIgnorePct"), 0, 1),
                resIgnoreFlat = A("resIgnoreFlat"),
                resIgnorePct = Clamp(A("resIgnorePct"), 0, 1),
                dmgDealtMul = M("dmgDealtMul"),
                physDealtMul = M("physDealtMul"),
                artsDealtMul = M("artsDealtMul"),
                dmgTakenMul = M("dmgTakenMul"),
                physTakenMul = M("physTakenMul"),
                artsTakenMul = M("artsTakenMul"),
                trueTakenMul = M("trueTakenMul"),
                elemTakenMul = M("elemTakenMul"),
                elementalTakenMul = M("elementalTakenMul"),
                healingDealtMul = M("healingDealtMul"),
                healingTakenMul = M("healingTakenMul"),
                atkScaleMul = M("atkScaleMul"),
                spRecovery = Math.Max(0, Fin((b["spRecovery"] + A("spRecoveryFlat")) * M("spRecoveryMul"), 0)),
                spCostFlat = A("spCostFlat"),
                redeployMul = M("redeployMul"),
                costMul = M("costMul"),
                hpRegen = Fin(b["hpRecoveryPerSec"] + A("hpRegen") + A("hpRegenRatio") * maxHp, 0),
                shield = agg.shield,
                flags = new Dictionary<string, bool>(agg.flags, StringComparer.Ordinal),
            };
            outp.flags["stun"] = (agg.flags.TryGetValue("stun", out var st) && st)
                || (agg.flags.TryGetValue("freeze", out var fz) && fz)
                || (agg.flags.TryGetValue("sleep", out var sl) && sl)
                || (agg.flags.TryGetValue("levitate", out var lv) && lv)
                || (agg.flags.TryGetValue("exile", out var ex) && ex);
            // 0.4 units.js `_recalc`：`if (!this._s || Math.abs(this._s.interval - s.interval) > 1e-9) this._rateDirty = true;`
            if (_s == null || Math.Abs(_s.interval - outp.interval) > 1e-9) _rateDirty = true;
            _s = outp;
            _dirty = false;
            if (alive && prevMax > 0 && Math.Abs(prevMax - maxHp) > 1e-9)
                hp = Clamp(Fin(hp * (maxHp / prevMax), maxHp), 0, maxHp);
        }

        static double Clamp(double v, double a, double b) => v < a ? a : v > b ? b : v;

        public Dictionary<string, bool> flags => s.flags;

        public bool canAct => alive && deployed && !hidden && !(s.flags.TryGetValue("stun", out var st) && st);

        public bool hasFlag(string k) => s.flags.TryGetValue(k, out var v) && v;

        public bool isFlying
        {
            get
            {
                if (side == "enemy")
                {
                    var f = s.flags;
                    if (f.TryGetValue("levitate", out var lv) && lv) return true;
                    if (f.TryGetValue("groundbind", out var gb) && gb) return false;
                    return motion == "FLY" || (f.TryGetValue("float", out var fl) && fl);
                }
                return motion == "FLY";
            }
        }

        public double hpRatio { get { double mh = s.maxHp; return mh > 0 ? hp / mh : 0; } }

        public int statusFlags => Snapshot.FlagsOf(this);

        public string dmgType
        {
            get
            {
                if (profile != null && profile.dmgType != null) return profile.dmgType;
                if (def != null && def.TryGetValue("dmgType", out var dd) && dd is string ds) return ds;
                return "phys";
            }
        }

        public double weight => s.massLevel;

        public double spMax => skill != null ? skill.spCost : 0;
        public double sp => skill != null ? skill.sp : 0;

        public bool isOp => kind == "op";
        public bool isEnemy => side == "enemy";
        public bool isAlly => side == "ally";

        /// <summary>0.4 units.js `isEnemyEntity`：按实体类别判断（炎佑这类「敌方记录的友军」仍走敌人元素规则）。</summary>
        public bool isEnemyEntity => kind == "enemy" || (defId != null && defId.StartsWith("enemy_", StringComparison.Ordinal));

        public double gaugeMax
        {
            get
            {
                bool bossRank = def != null && def.TryGetValue("rank", out var rk) && (rk as string) == "BOSS";
                return isEnemyEntity && (isBoss || bossRank) ? Constants.ELEMENT_GAUGE_MAX_LEADER : Constants.ELEMENT_GAUGE_MAX;
            }
        }

        public double elemRatio(string el) => (elem.TryGetValue(el, out var v) ? v : 0) / gaugeMax;

        public Buff FindBuff(string key)
        {
            foreach (var b in buffs) if (b.key == key) return b;
            return null;
        }
        public bool HasBuff(string key) => FindBuff(key) != null;

        public override string ToString() => kind + "#" + id + "(" + name + ")";

        // ---- IBodyUnit ----
        double IBodyUnit.x => x;
        double IBodyUnit.y => y;
        string IBodyUnit.side => side;
        HitArea? IBodyUnit.hitArea
        {
            get
            {
                if (def != null && def.TryGetValue("hitArea", out var ha) && ha is Dictionary<string, object> d)
                    return Body.NormHitArea(d);
                return null;
            }
        }
    }
}
