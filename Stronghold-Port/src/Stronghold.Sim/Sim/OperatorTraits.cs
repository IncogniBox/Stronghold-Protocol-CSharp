// Stronghold.Sim / OperatorTraits.cs
//
// 逐行移植自原工程 public/js/battle/operatorTraits.js 中**可判定的那部分**（声明式特质运行时）：
//   * `TraitTable(raw)` —— `raw.garrisons` 里带 `operatorTrait` 的记录；
//   * `ShouldInstall(contentMode, kind, mem)` —— `full` + `op` + 未装过的三道门；
//   * `Matches(trait, charId, golden)` —— `charId` 相同且 `elite === !!isGolden`；
//   * `Env(unitDef, trait, defaultBudget)` —— `bb`（`def.skill.bb ?? {}`）、`chess = def.raw`、`budget = spec.budget ?? 默认`；
//   * `SplitConditions` / `OnField` / `Accepts` —— `element` / `targetOnField` / `selfOnField` 从 `if` 里提出来，
//     其余条件原样留下（宿主拿 rest 去 `evalCond`）；
//   * `Lower` —— 数组里 `layers.bond === 'selfActive'` 按持主盟约展开（`activeOnly: true`）、
//     `layers.maxPerBattle` / `activeOnly` 变成**每次读取都消耗**的预算，`layers.bond` 改写成路由键；
//   * `TraitRouter` —— 路由键 `@operatorTrait:<序号>` 与 `addLayers` 的改写（只改 `plugin:<包>` 且来源匹配的那次）；
//   * `PrepareTalents` —— 逐条 talent 的 lower + 条件拆分 + `elementBurst` 标记；
//   * `ElementBurstGate` —— 条件 / 冷却（1e-9 容差）/ `deploySeq` 变化时重置 last。
// Battle / vocab / DOM 的接线仍是宿主的事。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>
    /// 装载侧：`installServerOperatorTraits(data)`（服务端宿主）+ `installOperatorTraits` 的 `_setupUnit` 补丁。
    /// 原版把表挂在 Battle.prototype 的模块级 state 上；这里按战斗实例存（同一进程里多场并行也不会串）。
    /// </summary>
    public sealed partial class Battle
    {
        List<object> _operatorTraitTable;
        OperatorTraits.TraitRouter _traitRouter;

        internal List<object> operatorTraitTable => _operatorTraitTable ?? (_operatorTraitTable = new List<object>());

        /// <summary>`traitLayerRoute` 的 `battle.addLayers` 改写：这份战斗自己一份路由表。</summary>
        internal OperatorTraits.TraitRouter TraitRouter => _traitRouter ?? (_traitRouter = new OperatorTraits.TraitRouter(
            (playerId, id, n, reason, opts) => AddLayersCore(playerId, id, n is double d ? d : Json.Num(n), reason, opts)));
    }

    public static class OperatorTraits
    {
        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool Truthy(object v) => Json.Truthy(v);

        static bool JsEquals(object a, object b)
        {
            if (a == null || b == null) return a == null && b == null;
            if (a is double da && b is double db) return da == db;
            return a.Equals(b);
        }

        /// <summary>`Object.values(raw?.garrisons ?? {}).filter(g => g.operatorTrait)`。</summary>
        public static List<object> TraitTable(Dictionary<string, object> raw)
        {
            var outp = new List<object>();
            if (!(Get(raw, "garrisons") is Dictionary<string, object> gs)) return outp;
            foreach (var kv in gs)
                if (kv.Value is Dictionary<string, object> rec && Truthy(Get(rec, "operatorTrait")))
                    outp.Add(rec);
            return outp;
        }

        /// <summary>安装门：`contentMode === 'full'`、`unit.kind === 'op'`、`unit.mem.operatorTraitsInstalled` 为假。</summary>
        public static bool ShouldInstall(string contentMode, string kind, Dictionary<string, object> mem)
            => contentMode == "full" && kind == "op" && !Truthy(Get(mem, "operatorTraitsInstalled"));

        /// <summary>`tr.charId === unit.def.charId && tr.elite === !!rec.isGolden`。</summary>
        public static bool Matches(Dictionary<string, object> trait, string charId, bool golden)
            => Get(trait, "charId") is string cid && cid == charId && Truthy(Get(trait, "elite")) == golden;

        /// <summary>`{ bb, chess, def, pluginId, budget, spec }`。</summary>
        public static Dictionary<string, object> Env(Dictionary<string, object> unitDef, Dictionary<string, object> trait, object defaultBudget)
        {
            var skill = Get(unitDef, "skill") as Dictionary<string, object>;
            object bb = Get(skill, "bb");
            var spec = Get(trait, "spec") as Dictionary<string, object>;
            object budget = spec != null && spec.ContainsKey("budget") ? spec["budget"] : defaultBudget;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["bb"] = bb != null ? bb : new Dictionary<string, object>(StringComparer.Ordinal),
                ["chess"] = Get(unitDef, "raw"),
                ["def"] = unitDef,
                ["pluginId"] = Get(trait, "pluginId"),
                ["budget"] = budget,
                ["spec"] = spec,
            };
        }

        /// <summary>`if` 的三项前置条件与剩余条件。</summary>
        public sealed class Conditions
        {
            public bool hasElement, hasTargetOnField, hasSelfOnField;
            public object element, targetOnField, selfOnField;
            public Dictionary<string, object> rest = new Dictionary<string, object>(StringComparer.Ordinal);
        }

        public static Conditions SplitConditions(object ifNode)
        {
            var d = ifNode as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var outp = new Conditions();
            foreach (var kv in d)
            {
                if (kv.Key == "element") { outp.hasElement = true; outp.element = kv.Value; }
                else if (kv.Key == "targetOnField") { outp.hasTargetOnField = true; outp.targetOnField = kv.Value; }
                else if (kv.Key == "selfOnField") { outp.hasSelfOnField = true; outp.selfOnField = kv.Value; }
                else outp.rest[kv.Key] = kv.Value;
            }
            return outp;
        }

        /// <summary>`onField(u)`：活着、未隐藏、未移除，且是敌人或已部署。</summary>
        public static bool OnField(Dictionary<string, object> u)
            => u != null && Truthy(Get(u, "alive")) && !Truthy(Get(u, "hidden")) && !Truthy(Get(u, "removed"))
               && (Get(u, "side") as string == "enemy" || Truthy(Get(u, "deployed")));

        /// <summary>`accepts(ctx)`：三项前置条件逐条比对。</summary>
        public static bool Accepts(Dictionary<string, object> ctx, Conditions c, Dictionary<string, object> unit)
        {
            if (c.hasElement && !JsEquals(Get(ctx, "element"), c.element)) return false;
            if (c.hasTargetOnField && OnField(Get(ctx, "target") as Dictionary<string, object>) != Truthy(c.targetOnField)) return false;
            if (c.hasSelfOnField && OnField(unit) != Truthy(c.selfOnField)) return false;
            return true;
        }

        // ---------------------------------------------------------------------------------------------
        // 层预算 / 路由
        // ---------------------------------------------------------------------------------------------

        /// <summary>`layers` 的预算体：每次读取 `amount` 都消耗一次，`used` 只增不减。</summary>
        public sealed class TraitLayers
        {
            public object amount;
            public double cap = double.PositiveInfinity;
            public bool activeOnly;
            public object originalBond;
            public Func<object, bool> BondActive;
            public readonly Dictionary<string, object> rest = new Dictionary<string, object>(StringComparer.Ordinal);
            double used;

            /// <summary>读一次 `layers.amount`（`resolve` 用来把值表达式解析成数字；不传则只认字面 double）。</summary>
            public double Next(Func<object, double> resolve = null)
            {
                if (activeOnly && !(BondActive != null && BondActive(originalBond))) return 0;
                double a = resolve != null ? resolve(amount) : amount is double d ? d : double.NaN;
                double n = Math.Max(0, Math.Min(a, cap - used));
                used += n;
                return n;
            }
        }

        /// <summary>`traitLayerRoute` 的路由表与 `battle.addLayers` 的改写。</summary>
        public sealed class TraitRouter
        {
            sealed class RouteEntry
            {
                public object unit;
                public string pluginId;
                public object bond;
            }

            readonly Dictionary<string, RouteEntry> _routes = new Dictionary<string, RouteEntry>(StringComparer.Ordinal);
            readonly Action<object, string, object, string, Dictionary<string, object>> _add;

            public TraitRouter(Action<object, string, object, string, Dictionary<string, object>> addLayers) { _add = addLayers; }

            /// <summary>`traitLayerRoute`：返回 `@operatorTrait:<已登记数量>`。</summary>
            public object Route(object unit, string pluginId, object bond)
            {
                string key = "@operatorTrait:" + _routes.Count;
                _routes[key] = new RouteEntry { unit = unit, pluginId = pluginId, bond = bond };
                return key;
            }

            /// <summary>这条层增益是不是某个特质路由键；是的话给出真正的盟约 id（Battle.addLayers 用它改道）。</summary>
            public bool TryTake(string id, string reason, Dictionary<string, object> opts, out string bond)
            {
                bond = null;
                if (id == null || !_routes.TryGetValue(id, out var r)) return false;
                if (!ReferenceEquals(Get(opts, "source"), r.unit) || reason != "plugin:" + r.pluginId) return false;
                bond = r.bond as string;
                return true;
            }

            /// <summary>包住 `battle.addLayers`：只有来源与 reason 都对上才改道成 `garrison`。</summary>
            public void AddLayers(object playerId, string id, object n, string reason, Dictionary<string, object> opts)
            {
                if (_routes.TryGetValue(id, out var r)
                    && ReferenceEquals(Get(opts, "source"), r.unit)
                    && reason == "plugin:" + r.pluginId)
                {
                    _add(playerId, r.bond as string, n, "garrison", opts);
                    return;
                }
                _add(playerId, id, n, reason, opts);
            }
        }

        /// <summary>`lower` 的上下文。</summary>
        public sealed class LowerCtx
        {
            public List<object> ownBonds = new List<object>();
            public TraitRouter router;
            public object unit;
            public string pluginId;
            /// <summary>`battle.getPlayer(unit.ownerId)?.bonds[bond]?.active`（bond 是改写**之前**的 id）。</summary>
            public Func<object, bool> bondActive;
        }

        static Dictionary<string, object> Shallow(Dictionary<string, object> d)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (d != null) foreach (var kv in d) outp[kv.Key] = kv.Value;
            return outp;
        }

        /// <summary>`lower(value)`：selfActive 展开 → 递归 → 预算包装 → 路由键改写。</summary>
        public static object Lower(object value, LowerCtx ctx)
        {
            if (value is List<object> arr)
            {
                var outp = new List<object>();
                foreach (var x in arr)
                {
                    var xd = x as Dictionary<string, object>;
                    var ly = Get(xd, "layers") as Dictionary<string, object>;
                    if (ly != null && Get(ly, "bond") as string == "selfActive")
                    {
                        foreach (var bond in ctx.ownBonds ?? new List<object>())
                        {
                            var copy = Shallow(xd);
                            var ly2 = Shallow(ly);
                            ly2["bond"] = bond;
                            ly2["activeOnly"] = true;
                            copy["layers"] = ly2;
                            outp.Add(Lower(copy, ctx));
                        }
                    }
                    else outp.Add(Lower(x, ctx));
                }
                return outp;
            }

            if (!(value is Dictionary<string, object> d)) return value;

            var outd = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in d) outd[kv.Key] = Lower(kv.Value, ctx);

            if (outd.TryGetValue("layers", out var layersVal) && layersVal is Dictionary<string, object> body)
            {
                bool hasMax = body.ContainsKey("maxPerBattle");
                bool hasActiveOnly = body.ContainsKey("activeOnly");
                if (hasMax || hasActiveOnly)
                {
                    var wrapped = new TraitLayers
                    {
                        amount = body.ContainsKey("amount") ? body["amount"] : null,
                        cap = body.ContainsKey("maxPerBattle") && body["maxPerBattle"] is double capd ? capd : double.PositiveInfinity,
                        activeOnly = Truthy(body.ContainsKey("activeOnly") ? body["activeOnly"] : null),
                        originalBond = body.ContainsKey("bond") ? body["bond"] : null,
                        BondActive = ctx.bondActive,
                    };
                    foreach (var kv in body)
                        if (kv.Key != "amount" && kv.Key != "maxPerBattle" && kv.Key != "activeOnly")
                            wrapped.rest[kv.Key] = kv.Value;
                    outd["layers"] = wrapped;
                }

                object routeKey = ctx.router != null ? ctx.router.Route(ctx.unit, ctx.pluginId, Get(body, "bond")) : null;
                if (routeKey != null)
                {
                    if (outd["layers"] is TraitLayers tl) tl.rest["bond"] = routeKey;
                    else body["bond"] = routeKey;
                }
            }
            return outd;
        }

        /// <summary>一条已 lower、条件已拆好的 talent。</summary>
        public sealed class PreparedTalent
        {
            /// <summary>`entry`：lower 之后、`if` 已换成 rest 的节点。</summary>
            public Dictionary<string, object> entry;
            public Conditions conditions;
            /// <summary>`when === 'elementBurst'`（走事件窗口），否则走 `installTrigger`。</summary>
            public bool elementBurst;
        }

        /// <summary>`installTrait` 的逐条 talent 准备（不含 Battle / vocab 接线）。</summary>
        public static List<PreparedTalent> PrepareTalents(Dictionary<string, object> trait, LowerCtx ctx)
        {
            var outp = new List<PreparedTalent>();
            var spec = Get(trait, "spec") as Dictionary<string, object>;
            if (!(Get(spec, "talents") is List<object> talents)) return outp;
            foreach (var original in talents)
            {
                if (!(Lower(original, ctx) is Dictionary<string, object> entry)) continue;
                var conds = SplitConditions(Get(entry, "if"));
                entry["if"] = conds.rest;
                outp.Add(new PreparedTalent
                {
                    entry = entry,
                    conditions = conds,
                    elementBurst = Get(entry, "when") as string == "elementBurst",
                });
            }
            return outp;
        }

        /// <summary>`elementBurst` 的触发窗口：条件 → 冷却（1e-9 容差）→ 执行；`deploySeq` 变了就重置。</summary>
        public sealed class ElementBurstGate
        {
            object _seq;
            double _last = double.NegativeInfinity;

            public ElementBurstGate(object deploySeq) { _seq = deploySeq; }

            /// <summary>`seq !== unit.deploySeq` 时重置 `last`。</summary>
            public void Sync(object deploySeq)
            {
                if (!JsEquals(_seq, deploySeq)) { _seq = deploySeq; _last = double.NegativeInfinity; }
            }

            /// <summary>跑一次：accepts → 冷却 → evalCond → run；`run` 成功时记 `last = time`。</summary>
            public bool TryFire(double time, double cooldown, Func<bool> accepts, Func<bool> evalCond, Func<bool> run)
            {
                if (accepts != null && !accepts()) return false;
                if (cooldown > 0 && time - _last < cooldown - 1e-9) return false;
                if (evalCond != null && !evalCond()) return false;
                if (run != null && run()) { _last = time; return true; }
                return false;
            }
        }

        // ---------------------------------------------------------------------------------------------
        // 装载（public/js/battle/operatorTraits.js 的 installOperatorTraits）
        // ---------------------------------------------------------------------------------------------

        /// <summary>`onField(u)`：活着、未隐藏、未移除，且是敌人或已部署。</summary>
        static bool OnField(Unit u)
            => u != null && u.alive && !u.hidden && !u.removed && (u.side == "enemy" || u.deployed);

        /// <summary>`accepts(ctx)`：三项前置条件逐条比对（战斗里的单位 / 元素爆发上下文）。</summary>
        static bool Accepts(ElementBurstCtx c, Conditions conds, Unit self)
        {
            if (conds.hasElement && !Equals(c.element, conds.element as string)) return false;
            if (conds.hasTargetOnField && OnField(c.target) != Truthy(conds.targetOnField)) return false;
            if (conds.hasSelfOnField && OnField(self) != Truthy(conds.selfOnField)) return false;
            return true;
        }

        /// <summary>
        /// `_setupUnit` 的包装：原函数跑完后，按 `full` + `op` + 未装过的门给这只单位装声明式特质。
        /// 表为空时什么也不做（与原版「没有 operatorTrait 就还原原型」等价）。
        /// </summary>
        public static void InstallOnUnit(Battle battle, Unit unit)
        {
            var table = battle.operatorTraitTable;
            if (table == null || table.Count == 0) return;
            if (!ShouldInstall(battle.contentMode, unit.kind, unit.mem)) return;
            unit.mem["operatorTraitsInstalled"] = true;
            var def = unit.def;
            string charId = Get(def, "charId") as string;
            bool golden = Truthy(Get(Get(def, "raw") as Dictionary<string, object>, "isGolden"));
            foreach (var g in table)
            {
                var trait = Get(g as Dictionary<string, object>, "operatorTrait") as Dictionary<string, object>;
                if (trait == null || !Matches(trait, charId, golden)) continue;
                InstallTrait(battle, unit, trait);
            }
        }

        /// <summary>`installTrait(battle, unit, trait, ownBonds)`：逐条 talent lower + 条件拆分后接线。</summary>
        public static void InstallTrait(Battle battle, Unit unit, Dictionary<string, object> trait)
        {
            var def = unit.def;
            var spec = Get(trait, "spec") as Dictionary<string, object>;
            object rawBudget = spec != null && spec.ContainsKey("budget") ? spec["budget"] : null;
            var skillDef = Get(def, "skill") as Dictionary<string, object>;
            var env = new DslEnv
            {
                bb = Get(skillDef, "bb") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal),
                chess = Get(def, "raw") as Dictionary<string, object>,
                def = def,
                pluginId = Get(trait, "pluginId") as string,
                budget = rawBudget != null ? Json.Num(rawBudget, DslBudget.DEFAULT_BUDGET) : DslBudget.DEFAULT_BUDGET,
                spec = spec,
            };
            var ctx = new LowerCtx
            {
                ownBonds = ContentSupport.UnitBonds(battle, unit).Cast<object>().ToList(),
                router = battle.TraitRouter,
                unit = unit,
                pluginId = Get(trait, "pluginId") as string,
                bondActive = bond => ContentSupport.BondActive(battle, unit.ownerId, bond as string),
            };
            foreach (var p in PrepareTalents(trait, ctx))
            {
                if (p.elementBurst)
                {
                    var gate = new ElementBurstGate(unit.deploySeq);
                    var entry = p.entry;
                    battle.On("elementBurst", (c, _) =>
                    {
                        if (!(c is ElementBurstCtx ec)) return;
                        gate.Sync(unit.deploySeq);
                        if (!Accepts(ec, p.conditions, unit)) return;
                        var rt = DslVocab.MakeRuntime(battle, unit, env);
                        rt.target = ec.target;
                        double cd = DslVocab.ResolveValue(Get(entry, "cooldown"), env, rt);
                        // 与 vocab.tryFire 同一个 epsilon 安全判据，但不改那份已被哈希钉住的模块。
                        gate.TryFire(battle.time, cd, null,
                            () => DslVocab.EvalCond(Get(entry, "if") as Dictionary<string, object>, rt),
                            () => DslVocab.RunActions(Get(entry, "do") as List<object>, rt));
                    }, 0, unit);
                }
                else DslVocab.InstallTrigger(p.entry, battle, unit, env);
            }
        }

        // ---------------------------------------------------------------------------------------------
        // 层允许（operatorTraits.js 的 operatorTraitLayerAllowance / requiresTraitLayerAuthority）
        // ---------------------------------------------------------------------------------------------

        static object Get(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> Obj(object o) => o as Dictionary<string, object>;
        static Dictionary<string, object> Obj(object o, string k) => Get(o, k) as Dictionary<string, object>;
        static List<object> Arr(object o, string k) => Get(o, k) as List<object>;

        static Dictionary<string, object> PieceBondsView(IMatchGameData gd, Dictionary<string, object> rec,
            Dictionary<string, object> unit)
        {
            var mode = Rules.RuleOption(null, "morphPairing");
            var bonds = new List<string>();
            if (Get(rec, "bonds") is List<object> own)
                foreach (var b in own) if (b is string s) bonds.Add(s);
            foreach (var b in Rules.GrantedBondsByMorph(Arr(unit, "items") ?? new List<object>(),
                         id => gd.Item(id), mode, id => gd.Bond(id) != null))
                if (b is string s && !bonds.Contains(s)) bonds.Add(s);
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["bonds"] = bonds,
            };
        }

        /// <summary>
        /// 玩家参与的层节点给每条盟约的每场额度（`operatorTraitLayerAllowance`）：声明上限只描述可能性，不是已获得的证明。
        /// </summary>
        public static Dictionary<string, double> OperatorTraitLayerAllowance(Dictionary<string, object> player, IMatchGameData gd)
        {
            var outp = new Dictionary<string, double>(StringComparer.Ordinal);
            var table = TraitTable(gd?.Raw as Dictionary<string, object>);
            if (table.Count == 0) return outp;
            var diyData = new DiyData
            {
                chess = Obj(gd.Raw, "chess"),
                backups = Obj(gd.Raw, "backups"),
            };
            foreach (var uRaw in Arr(player, "units") ?? new List<object>())
            {
                var u = uRaw as Dictionary<string, object>;
                if (u == null || Equals(Get(u, "kind"), "token")) continue;
                var baseRec = gd.Chess(Get(u, "chessId") as string);
                var rec = Equals(Get(u, "standIn"), true) ? gd.StandIn(Get(u, "chessId") as string)
                    : Truthy(Get(u, "diy")) && Truthy(Get(baseRec, "isDiy"))
                        ? Diy.DiyRecordOf(baseRec, Obj(Get(u, "diy")), diyData)
                        : baseRec;
                if (rec == null) continue;
                var ownBonds = PieceBondsView(gd, rec, u)["bonds"] as List<string> ?? new List<string>();
                void Visit(object node)
                {
                    if (node is List<object> arr)
                    {
                        foreach (var x in arr) Visit(x);
                        return;
                    }
                    if (!(node is Dictionary<string, object> d)) return;
                    if (d.TryGetValue("layers", out var lv) && lv is Dictionary<string, object> ly)
                    {
                        double maxPerBattle = ly.TryGetValue("maxPerBattle", out var mp) && mp is double mpd
                            ? mpd : double.PositiveInfinity;
                        object bond = ly.TryGetValue("bond", out var bv) ? bv : null;
                        if (Equals(bond, "selfActive"))
                        {
                            foreach (var id in ownBonds.OfType<string>())
                                outp[id] = (outp.TryGetValue(id, out var cur) ? cur : 0) + maxPerBattle;
                        }
                        else if (bond is string bid)
                        {
                            outp[bid] = (outp.TryGetValue(bid, out var cur) ? cur : 0) + maxPerBattle;
                        }
                    }
                    foreach (var v in d.Values) Visit(v);
                }
                foreach (var g in table)
                {
                    if (!(g is Dictionary<string, object> gd0)) continue;
                    var tr = Obj(gd0, "operatorTrait");
                    if (tr == null || !Equals(Get(tr, "charId"), Get(rec, "charId"))) continue;
                    if (!Equals(Truthy(Get(tr, "elite")), Truthy(Get(rec, "isGolden")))) continue;
                    Visit(Get(Obj(tr, "spec"), "talents"));
                }
            }
            return outp;
        }

        /// <summary>[ASSUMED] 服务端必须自行推导这些字段（含首领）；客户端的任何声明上限都不能证明一次爆发发生过。</summary>
        public static bool RequiresTraitLayerAuthority(Dictionary<string, object> spec, IMatchGameData gd)
        {
            if (Obj(spec, "flags") is Dictionary<string, object> flags && Equals(Get(flags, "layerGainsEnabled"), false))
                return false;
            foreach (var p in (Arr(spec, "players") ?? new List<object>()).OfType<Dictionary<string, object>>())
                if (OperatorTraitLayerAllowance(p, gd).Count > 0) return true;
            return false;
        }

        // ---------------------------------------------------------------------------------------------
        // 备战钩子（operatorTraits.js 的 operatorTraitHandler / hasTraitFor）
        // ---------------------------------------------------------------------------------------------

        /// <summary>对局钩子 → 特质 meta 的 `when`。</summary>
        public static readonly Dictionary<string, string> TRAIT_EVENTS = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["onTraitGain"] = "gain", ["onTraitDeploy"] = "deploy", ["onRoundStart"] = "roundStart",
            ["onBuy"] = "buy", ["onSold"] = "sell", ["onMerge"] = "merge", ["onLevelUp"] = "levelUp",
            ["onBattleResult"] = "battleResult",
        };

        /// <summary>这名干员有 operatorTrait 记录吗。</summary>
        public static bool HasTraitFor(IMatchGameData gd, string charId)
            => TraitTable(gd?.Raw as Dictionary<string, object>).OfType<Dictionary<string, object>>()
                .Any(g => Get(Obj(g, "operatorTrait"), "charId") is string cid && cid == charId);

        /// <summary>
        /// 一条 operatorTrait 在某个钩子上的处理器：把 `spec.meta.on` 里对应 `when` 的条目改写成 roundStart，
        /// 并把 `gainItem.count` 展开成多条（与官方内容模块同一份编译）。
        /// 返回 `{ [hook]: fn }`；没有对应条目时返回空表。
        /// </summary>
        public static Dictionary<string, Action<DslMetaCtx, Dictionary<string, object>>> OperatorTraitHandler(
            Dictionary<string, object> trait, string hook)
        {
            var outp = new Dictionary<string, Action<DslMetaCtx, Dictionary<string, object>>>(StringComparer.Ordinal);
            if (trait == null || hook == null || !TRAIT_EVENTS.TryGetValue(hook, out var when)) return outp;
            var meta = Obj(Get(Obj(trait, "spec"), "meta"));
            var on = (Arr(meta, "on") ?? new List<object>()).OfType<Dictionary<string, object>>()
                .Where(e => Equals(Get(e, "when"), when)).ToList();
            if (on.Count == 0) return outp;
            var entries = new List<object>();
            foreach (var e in on)
            {
                var copy = new Dictionary<string, object>(e, StringComparer.Ordinal) { ["when"] = "roundStart" };
                var actions = new List<object>();
                foreach (var action in (Arr(e, "do") ?? new List<object>()).OfType<Dictionary<string, object>>())
                {
                    var gain = Obj(action, "gainItem");
                    if (gain == null) { actions.Add(action); continue; }
                    double count = gain.ContainsKey("count") && gain["count"] != null ? Json.Num(gain["count"]) : 1;
                    int n = count > 0 && !double.IsNaN(count) && !double.IsInfinity(count) ? (int)Math.Floor(count) : 0;
                    for (int i = 0; i < n; i++)
                        actions.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["gainItem"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["item"] = Get(gain, "item") },
                        });
                }
                copy["do"] = actions;
                entries.Add(copy);
            }
            var spec = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["dsl"] = 1.0,
                ["meta"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["on"] = entries,
                },
            };
            var compiled = MatchDslMeta.CompileDslMeta(spec,
                new DslOpts { pluginId = Get(trait, "pluginId") as string });
            if (compiled.TryGetValue("onRoundStart", out var fn)) outp[hook] = fn;
            return outp;
        }
    }
}
