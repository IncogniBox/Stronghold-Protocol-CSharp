// Stronghold.Sim / Content.cs
//
// 逐行移植自原工程 server/sim/content/index.js：
//   isStandInDef / isDiyDef / kitKeyOf / inputLoadout / syncUnitLoadout / selectedSkillId / skillIsDefault /
//   kitOf / fallbackKit（content/generic.js 的回退）/ selectSkillSpec / setupUnitKit。
// kit 注册表在 Kits/（Tier1 … Tier4、OpKits …），generic 回退见 FallbackKit。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>一个单位的 PlayerBattleInput 条目给出的 loadout（content/index.js inputLoadout）。</summary>
    public sealed class UnitInputLoadout
    {
        /// <summary>JS `Object.keys(lo).length`（条目里带没带任何 loadout 字段）。</summary>
        public bool any;
        public BattleLoadout lo = new BattleLoadout();
    }

    public static class Content
    {
        static object Get(object o, string k) => o is Dictionary<string, object> d && d.TryGetValue(k, out var v) ? v : null;

        /// <summary>补位：以别人的身体上场的棋子（getStandIn 的 def，standInFor ≠ charId）。</summary>
        public static bool IsStandInDef(Dictionary<string, object> def)
            => def != null && Json.Truthy(Get(def, "standInFor")) && Get(def, "charId") is string cid && cid.Length > 0
               && !string.Equals(cid, Get(def, "standInFor") as string, StringComparison.Ordinal);

        /// <summary>自选棋子：以选中的干员身体上场的槽位（getDiy 的 def，diyFor + charId）。</summary>
        public static bool IsDiyDef(Dictionary<string, object> def)
            => def != null && Json.Truthy(Get(def, "diyFor")) && Get(def, "charId") is string cid && cid.Length > 0;

        /// <summary>身体属于另一个角色的 def（补位 / 自选）：它的 kit 按 charId 索引。</summary>
        public static bool IsOtherBody(Dictionary<string, object> def) => IsStandInDef(def) || IsDiyDef(def);

        /// <summary>
        /// `kitOf` 命中的那个**键**（null = 没命中）。键顺序只有这一份：补位 / 自选只看 charId；其余 def 依次
        /// baseId → id → 去掉 _a/_b 的 id。`??` 语义：第一个非 null 的值胜出。
        /// </summary>
        public static string KitKeyOf(Dictionary<string, object> def, IDictionary<string, object> reg)
        {
            if (def == null || reg == null) return null;
            if (IsOtherBody(def))
            {
                string charId = Get(def, "charId") as string;
                return charId != null && reg.ContainsKey(charId) && reg[charId] != null ? charId : null;
            }
            string baseId = Get(def, "baseId") is string bs ? bs : null;
            string id = Get(def, "id") is string istr ? istr : null;
            string src = baseId ?? id ?? "";
            string bare = src.EndsWith("_a", StringComparison.Ordinal) || src.EndsWith("_b", StringComparison.Ordinal)
                ? src.Substring(0, src.Length - 2) : src;
            foreach (var k in new[] { baseId, id, bare })
                if (k != null && reg.TryGetValue(k, out var v) && v != null) return k;
            return null;
        }

        /// <summary>单位自己的 PlayerBattleInput 条目（干员 kind≠token；召唤物 kind=token），没有则 null。</summary>
        public static Dictionary<string, object> InputEntry(Unit unit)
        {
            if (unit == null || unit.uid == null) return null;
            var ps = unit.player as PlayerState;
            var list = ps != null ? Get(ps.input, "units") as List<object> : null;
            if (list == null) return null;
            bool tok = unit.kind == "token";
            foreach (var x in list)
                if (x is Dictionary<string, object> v && Equals(Get(v, "uid"), unit.uid)
                    && ((Get(v, "kind") as string == "token") == tok))
                    return v;
            return null;
        }

        /// <summary>条目给出的 loadout；没有条目时 null。条目不带 loadout 字段 ⇒ 默认 loadout。</summary>
        public static UnitInputLoadout InputLoadoutOf(Unit unit)
        {
            var x = InputEntry(unit);
            if (x == null) return null;
            var lo = new BattleLoadout();
            bool any = false;
            if (Json.Truthy(Get(x, "standIn"))) { lo.standIn = true; any = true; }
            if (Get(x, "diy") is Dictionary<string, object> diy) { lo.diy = diy; any = true; }
            if (!lo.standIn && Get(x, "potential") is double pot && Potential.IsPotential(pot)) { lo.potential = pot; any = true; }
            bool hasSkill = Get(x, "skillIndex") != null;
            bool hasModule = Get(x, "moduleId") != null;
            if (hasSkill) { lo.skillIndex = (double)Get(x, "skillIndex"); any = true; }
            if (hasModule) { lo.moduleId = Get(x, "moduleId") as string; any = true; }
            return new UnitInputLoadout { any = any, lo = lo };
        }

        /// <summary>把 def 换到尚未部署的己方单位上（Battle._makeAlly 从 def 取的字段）。</summary>
        public static void SwapDef(Unit unit, Dictionary<string, object> def)
        {
            var st = Get(def, "stats") as Dictionary<string, object>;
            unit.def = def;
            unit.defId = Get(def, "id") as string;
            unit.name = Get(def, "name") as string;
            unit.rangeGrid = Get(def, "rangeGrid");
            void Put(string k) => unit.@base[k] = SimData.Num(Get(st, k), 0);
            Put("maxHp"); Put("atk"); Put("def"); Put("res"); Put("aspd"); Put("bat"); Put("blockCnt");
            Put("spRecovery"); Put("tauntLevel"); Put("massLevel"); Put("hpRecoveryPerSec"); Put("cost"); Put("respawnTime");
            unit.MarkDirty();
            unit.hp = unit.s != null ? unit.s.maxHp : SimData.Num(Get(st, "maxHp"), 0);
        }

        /// <summary>
        /// 战斗开始前对齐 loadout（DESIGN §16）：def 与自己的 PlayerBattleInput 条目不符时换成条目那份；召唤物跟主人
        /// （条目自带 inline def 的除外）。def 本来就一致时什么都不做。
        /// </summary>
        public static void SyncUnitLoadout(Battle battle, Unit unit)
        {
            if (battle == null || battle.started || unit == null || unit.deployed || unit.def == null || battle.data == null) return;
            if (unit.kind == "op")
            {
                var lo = InputLoadoutOf(unit);
                if (lo == null || battle.data == null) return;
                // 不带 loadout 字段的条目只有 def 自己带非默认 loadout 时才需要查一次
                bool defNonDefault = Get(unit.def, "loadout") is Dictionary<string, object> dl
                    && dl.TryGetValue("isDefault", out var idf) && idf is bool bd && !bd;
                if (!lo.any && !defNonDefault) return;
                var want = battle.data.GetChess(Get(unit.def, "id") as string, lo.lo);
                if (want != null && !ReferenceEquals(want, unit.def)
                    && Equals(Get(want, "id"), Get(unit.def, "id"))) SwapDef(unit, want);
            }
            else if (unit.kind == "token" && unit.ownerUnit != null && unit.ownerUnit.kind == "op")
            {
                // 输入条目自带 inline def 的召唤物永不替换
                if (Get(InputEntry(unit), "def") != null) return;
                var owner = unit.ownerUnit;
                SyncUnitLoadout(battle, owner);
                var olo = Get(owner.def, "loadout") as Dictionary<string, object>;
                if (olo == null) return;
                var want = battle.data.GetToken(unit.defId, Get(owner.def, "id") as string, BattleLoadoutOf(olo));
                if (want != null && !ReferenceEquals(want, unit.def)
                    && Equals(Get(want, "id"), Get(unit.def, "id"))) SwapDef(unit, want);
            }
        }

        /// <summary>def.loadout（棋盘记录上的那一份）→ BattleLoadout。</summary>
        static BattleLoadout BattleLoadoutOf(Dictionary<string, object> lo)
            => new BattleLoadout
            {
                skillIndex = Get(lo, "skillIndex") is double sk ? sk : (double?)null,
                moduleId = Get(lo, "moduleId") as string,
                standIn = Json.Truthy(Get(lo, "standIn")),
                diy = Get(lo, "diy") as Dictionary<string, object>,
                potential = Get(lo, "potential") is double p ? p : (double?)null,
            };

        /// <summary>def 选中技能的 id（没有技能时 null）。</summary>
        public static string SelectedSkillId(Dictionary<string, object> def)
            => Get(Get(def, "skill"), "id") as string ?? Get(Get(Get(def, "raw"), "skill"), "skillId") as string;

        /// <summary>def 选中的是不是该棋子的默认技能（没有 loadout 信息即默认）。补位 / 自选永远不是。</summary>
        public static bool SkillIsDefault(Dictionary<string, object> def)
        {
            if (IsOtherBody(def)) return false;
            var lo = Get(def, "loadout") as Dictionary<string, object>;
            return lo == null || !(lo.TryGetValue("skillIsDefault", out var v) && v is bool b && !b);
        }

        // =============================================================================================================
        // kit 解析（content/index.js 的 kitOf / selectSkillSpec / setupUnitKit / kitPackOf）

        /// <summary>kit 构建器 `(bb, chess, def) => Kit`。</summary>
        public delegate Dictionary<string, object> KitBuilder(Dictionary<string, object> bb,
            Dictionary<string, object> chess, Dictionary<string, object> def);

        /// <summary>内建 kit 注册表（kits/index.js 的 KITS；已登记 tier 1）。</summary>
        public static readonly Dictionary<string, object> KITS = Kits.Registry;

        /// <summary>包提供的 kit 归属（JS 的 WeakMap KIT_PACK，按对象身份记）。</summary>
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object, object> KIT_PACK
            = new System.Runtime.CompilerServices.ConditionalWeakTable<object, object>();

        /// <summary>这个 Kit 由哪个包提供（null = 引擎自己的 / 官方内容）。</summary>
        public static string KitPackOf(Dictionary<string, object> kit)
        {
            if (kit == null) return null;
            return KIT_PACK.TryGetValue(kit, out var v) ? v as string : null;
        }

        /// <summary>注册表查询：命中的那个 kit 构建器（键顺序与 KitKeyOf 是同一份）。</summary>
        public static KitBuilder RegisteredKit(Dictionary<string, object> def, IDictionary<string, object> reg,
            bool versionData = false)
        {
            // 官方注册表在「另一份版本」上要先核对 kit 当初为哪名干员而写（kits/index.js officialKitKey）
            if (versionData && ReferenceEquals(reg, Kits.Registry))
            {
                string ok = Kits.OfficialKey(def, true);
                return ok != null && Kits.Registry.TryGetValue(ok, out var builder) ? builder as KitBuilder : null;
            }
            string key = KitKeyOf(def, reg);
            if (key == null) return null;
            return reg[key] as KitBuilder;
        }

        /// <summary>
        /// 棋子 def 的 kit 构建器。`reg` 缺省 = 「扩展 → DSL → JSON SkillSpec → kitRef → 内建注册表」的 C2 顺序。
        /// </summary>
        public static KitBuilder KitOf(Dictionary<string, object> def, IDictionary<string, object> reg = null,
            bool versionData = false, string versionId = null)
        {
            if (def == null) return null;
            if (reg != null) return RegisteredKit(def, reg, versionData);
            // C2 顺序：扩展 → DSL → JSON SkillSpec → kitRef → 官方注册表
            var ext = RegisteredKit(def, Extensions.EXTENSIONS);
            if (ext == null && Get(def, "charId") is string charId && charId.StartsWith("char_x_", StringComparison.Ordinal)
                && Extensions.EXTENSIONS.TryGetValue(charId, out var xe)) ext = xe as KitBuilder;
            if (ext != null) return ext;
            var raw = Get(def, "raw") as Dictionary<string, object>;
            if (raw != null && Get(raw, "dsl") is Dictionary<string, object> dsl)
                return (bb, chess, d) =>
                    BindDefaultSkill(DslCompile.CompileDsl(dsl, new DslOpts { bb = bb, chess = chess, def = d }), chess, d);
            if (raw != null && Get(raw, "kitRef") is string kitRef)
            {
                var f = OfficialKit(kitRef);
                if (f == null) return null;
                return (bb, chess, d) => BindDefaultSkill(f(bb, chess, d), chess, d);
            }
            if (raw != null && Get(raw, "skillSpec") != null)
            {
                return (bb, chess, d) =>
                {
                    var specObj = Get(Get(chess, "skill"), "skillSpec") ?? Get(raw, "skillSpec");
                    var problems = PluginSkillSpec.ValidateSkillSpec(specObj);
                    var mods = Get(chess, "talentMods") as Dictionary<string, object>
                               ?? new Dictionary<string, object>(StringComparer.Ordinal);
                    if (problems.Count > 0 || !PluginSkillSpec.MatchesSchema(mods, PluginSkillSpec.MODS_SCHEMA))
                        throw new DslException("Invalid JSON SkillSpec", "PLUGIN_SKILL_SPEC");
                    var skills = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        [(Get(Get(d, "skill"), "id") as string) ?? "undefined"] =
                            PluginSkillSpec.ToSkillSpec(specObj as Dictionary<string, object>),
                    };
                    var outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["skills"] = skills };
                    if (mods.Count > 0)
                    {
                        var captured = mods;
                        outp["talents"] = KitShared.L(KitShared.M("install", (Action<Battle, Unit>)((b, u) =>
                            b.AddBuff(u, KitShared.M("key", "talent:plugin", "mods", captured,
                                "persist", true, "allowDead", true)))));
                    }
                    return outp;
                };
            }
            return StardustOverrides.Resolve(versionId, def, RegisteredKit(def, KITS, versionData));
        }

        /// <summary>`raw.kitRef` 指向的内建 kit（注册表键或文件名的 stem）。</summary>
        public static KitBuilder OfficialKit(string reference)
        {
            if (reference == null) return null;
            if (KITS.TryGetValue(reference, out var hit)) return hit as KitBuilder;
            string stem = reference.EndsWith(".js", StringComparison.Ordinal) ? reference.Substring(0, reference.Length - 3) : reference;
            if (stem.StartsWith("chess_", StringComparison.Ordinal))
                return KITS.TryGetValue(stem.Split('-')[0] + "_a", out var ck) ? ck as KitBuilder : null;
            string code = System.Text.RegularExpressions.Regex.Replace(stem, "^(op|standin)-", "");
            foreach (var kv in KITS)
                if (kv.Key.StartsWith("char_", StringComparison.Ordinal) && kv.Key.EndsWith("_" + code, StringComparison.Ordinal))
                    return kv.Value as KitBuilder;
            return null;
        }

        /// <summary>[ASSUMED] 单技能的自选 / 补位用该 kit 的默认技能（多技能克隆保留显式 skills[id]）。</summary>
        static Dictionary<string, object> BindDefaultSkill(Dictionary<string, object> kit, Dictionary<string, object> chess,
            Dictionary<string, object> d)
        {
            var skill = Get(kit, "skill");
            var chessSkills = Get(chess, "skills") as List<object>;
            var dSkill = Get(d, "skill") as Dictionary<string, object>;
            string dSkillId = Get(dSkill, "id") as string;
            var skills = Get(kit, "skills") as Dictionary<string, object>;
            if (skill != null && IsOtherBody(d) && chessSkills != null && chessSkills.Count == 1
                && dSkillId != null && (skills == null || !skills.ContainsKey(dSkillId)))
            {
                var merged = skills != null
                    ? new Dictionary<string, object>(skills, StringComparer.Ordinal)
                    : new Dictionary<string, object>(StringComparer.Ordinal);
                merged[dSkillId] = skill;
                var outp = new Dictionary<string, object>(kit, StringComparer.Ordinal) { ["skills"] = merged };
                return outp;
            }
            return kit;
        }

        /// <summary>通用 kit；补位 / 自选棋子再挂上 generic.js 能精确应用的数值天赋。</summary>
        public static Dictionary<string, object> FallbackKit(Dictionary<string, object> bb, Dictionary<string, object> raw,
            Dictionary<string, object> def)
        {
            var k = Generic.Kit(bb, raw, def);
            if (!IsOtherBody(def)) return k;
            var talents = Generic.Talents(def);
            if (talents.Count == 0) return k;
            var outp = new Dictionary<string, object>(k, StringComparer.Ordinal);
            var existing = Get(k, "talents") as List<object> ?? new List<object>();
            outp["talents"] = existing.Concat(talents).ToList();
            return outp;
        }

        /// <summary>换成「选中技能」的 spec：kit.skills[id] → kit.skill（仅默认技能）→ 通用 spec。</summary>
        public static Dictionary<string, object> SelectSkillSpec(Dictionary<string, object> kit,
            Dictionary<string, object> bb, Dictionary<string, object> raw, Dictionary<string, object> def)
        {
            string id = SelectedSkillId(def);
            var map = Get(kit, "skills") as Dictionary<string, object>;
            if (id != null && map != null && map.TryGetValue(id, out var sp))
            {
                var outp = new Dictionary<string, object>(kit, StringComparer.Ordinal)
                {
                    ["skill"] = sp ?? null, ["skillSource"] = "skills",
                };
                return outp;
            }
            if (SkillIsDefault(def)) return kit;
            var g = Generic.Kit(bb, raw, def);
            var own = Get(kit, "install") as Action<Battle, Unit>;
            var gen = Get(g, "install") as Action<Battle, Unit>;
            var o = new Dictionary<string, object>(kit, StringComparer.Ordinal)
            {
                ["skill"] = Get(g, "skill"), ["skillSource"] = "generic",
            };
            if (own != null && gen != null) o["install"] = (Action<Battle, Unit>)((b, u) => { own(b, u); gen(b, u); });
            else if (gen != null) o["install"] = gen;
            return o;
        }

        /// <summary>
        /// 解析一个己方单位的 Kit（content/index.js setupUnitKit）。`mode`：full（默认）/ generic / none。
        /// </summary>
        public static Dictionary<string, object> SetupUnitKit(Battle battle, Unit unit, string mode = "full")
        {
            try { SyncUnitLoadout(battle, unit); } catch { /* battle._handlerError('loadout') */ }
            if (mode == "none") return new Dictionary<string, object>(StringComparer.Ordinal);
            var def = unit.def ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var raw = Get(def, "raw") as Dictionary<string, object> ?? def;
            var bb = Get(Get(def, "skill"), "bb") as Dictionary<string, object>
                     ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var opts = battle?.opts;
            if (unit.kind == "token")
            {
                // 包的召唤物行为层（opts.tokenKits）优先，其次内建 tokens.kits（TokenKits.Registry）
                var injectedTok = Get(opts, "tokenKits") as Dictionary<string, object>;
                string defId = Get(def, "id") as string;
                object packTok = null;
                if (injectedTok != null && defId != null && injectedTok.TryGetValue(defId, out var tv)) packTok = tv;
                object tkObj = (mode == "full" || injectedTok != null) ? packTok : null;
                if (tkObj == null && mode == "full" && defId != null
                    && TokenKits.Registry.TryGetValue(defId, out var builtin)) tkObj = builtin;
                if (tkObj is KitBuilder tk)
                {
                    try
                    {
                        var k = tk(bb, raw, def);
                        if (k != null)
                        {
                            string owner = packTok != null ? PackOfKit(battle, "tokenKitOwners", Get(def, "id")) : null;
                            if (owner != null) KIT_PACK.AddOrUpdate(k, owner);
                            return k;
                        }
                    }
                    catch { /* battle._handlerError("tokenKit:…") */ }
                }
                return Get(def, "skill") != null ? Generic.Kit(bb, raw, def) : new Dictionary<string, object>(StringComparer.Ordinal);
            }
            if (unit.kind != "op") return new Dictionary<string, object>(StringComparer.Ordinal);
            var injected = Get(opts, "kits") as Dictionary<string, object>;
            Dictionary<string, object> kk = null;
            if (mode == "full" || injected != null)
            {
                bool versionData = battle?.data?.IsVersionData ?? false;
                string versionId = Get(Get(battle?.data?.Config, "version"), "id") as string;
                KitBuilder f = injected == null ? null : KitOf(def, injected, versionData);
                if (f == null && mode == "full") f = KitOf(def, null, versionData, versionId);
                if (f != null)
                {
                    string key = injected != null ? KitKeyOf(def, injected) : null;
                    string owner = key == null ? null : PackOfKit(battle, "kitOwners", key);
                    try
                    {
                        var made = f(bb, raw, def);
                        if (made != null)
                        {
                            var outp = SelectSkillSpec(made, bb, raw, def);
                            if (owner != null) KIT_PACK.AddOrUpdate(outp, owner);
                            kk = outp;
                        }
                    }
                    catch (Exception e)
                    {
                        string code = (e as DslException)?.code;
                        bool dslCode = code != null && System.Text.RegularExpressions.Regex.IsMatch(code, "^PLUGIN_DSL_[A-Z0-9_]+$");
                        // 带 DSL 的记录、或 DSL 代码的异常 = 内容集损坏：不回落通用 kit
                        if (dslCode || raw.ContainsKey("dsl"))
                        {
                            battle.contentFault = KitShared.M(
                                "layer", "setupUnitKit", "code", code ?? "PLUGIN_DSL_SHAPE", "message", e.Message);
                            throw;
                        }
                        string what = IsOtherBody(def) ? Get(def, "charId") as string : Get(def, "baseId") as string;
                        battle.HandlerError("kit:" + what, unit, e);
                    }
                }
            }
            if (kk == null) kk = FallbackKit(bb, raw, def);
            return kk;
        }

        static string PackOfKit(Battle battle, string key, object id)
        {
            var map = Get(battle?.opts, key) as Dictionary<string, object>;
            if (map == null || id == null) return null;
            string k = Convert.ToString(id, CultureInfo.InvariantCulture);
            return map.TryGetValue(k, out var owner) && owner is string s && s.Length > 0 ? s : null;
        }

        /// <summary>
        /// content/{bonds,bands,garrisons,items,choices}.js 的 registerMeta 组合（比赛层装配期调用一次）：
        /// bonds（support → core → addon）→ bands → garrisons → items → choices。
        /// </summary>
        public static MetaRegistry RegisterAllMeta(MetaRegistry registry, Dictionary<string, object> rawData)
        {
            registry = registry ?? new MetaRegistry();
            var data = rawData ?? new Dictionary<string, object>(StringComparer.Ordinal);
            ContentSupportMeta.RegisterSupportMeta(registry);
            ContentBondsCoreMeta.RegisterMeta(registry);
            ContentBondAddonMeta.RegisterMeta(registry);
            ContentBandsMeta.RegisterMeta(registry,
                Get(data, "bands") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal));
            ContentGarrisonsMeta.RegisterMeta(registry);
            ContentItemsMeta.RegisterMeta(registry);
            Choices.RegisterMeta(registry, data);
            return registry;
        }
    }
}
