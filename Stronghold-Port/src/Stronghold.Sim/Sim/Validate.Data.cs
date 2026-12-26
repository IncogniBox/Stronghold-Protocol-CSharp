// Stronghold.Sim / Validate.Data.cs
//
// 逐行移植自原工程 shared/plugins/validate.js 的运行期面：checkData / validateData（结构诊断 + 上限 + 引用检查）。
// 原工程的 checkData 依赖内容集构建器传入的 DSL / kit 校验与 contributions 归属，这里用可选委托表达。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed class ValidateOptions
    {
        /// <summary>官方 kitRef 是否存在（内容集提供）。</summary>
        public Func<object, bool> kitExists;
        /// <summary>用于上限与 effectRef 的原版表。</summary>
        public Dictionary<string, object> vanilla;
        /// <summary>记录路径 → 贡献它的插件 id。</summary>
        public Func<string, string> owners;
        /// <summary>DSL 校验器（引擎侧）；返回 { ok, problems: [{ code, path, zh }] }。</summary>
        public Func<object, Dictionary<string, object>, Dictionary<string, object>> validateDsl;
    }

    public static partial class Validate
    {
        static bool Finite(double d) => !double.IsNaN(d) && !double.IsInfinity(d);

        static bool IsInteger(object v) => v is double d && Finite(d) && Math.Floor(d) == d;

        static void CheckSpawnBudget(List<object> list, string path, Action<string, string, string> bad)
        {
            var rows = list.Where(s => Json.Truthy(s)
                    && (!Json.Truthy(Get(s, "action"))
                        || string.Equals(S(Get(s, "action")), "SPAWN", StringComparison.OrdinalIgnoreCase)))
                .ToList();
            if (rows.Count > PluginLimits.PLUGIN_SPAWN_ENTRIES)
                bad(path, "spawn entries exceed " + LevelNum(PluginLimits.PLUGIN_SPAWN_ENTRIES), "PLUGIN_DATA_LIMIT");
            double sum = 0;
            foreach (var s in rows)
            {
                var count = Get(s, "count");
                if (!IsInteger(count) || NumOf(count) < 1)
                    bad(path, "invalid spawn count, timing or route", "PLUGIN_DATA_REQUIRED");
                else if (NumOf(count) > PluginLimits.PLUGIN_SPAWN_TOTAL)
                    bad(path, "spawn count exceeds " + LevelNum(PluginLimits.PLUGIN_SPAWN_TOTAL), "PLUGIN_DATA_LIMIT");
                else sum += NumOf(count);
                var ri = Get(s, "routeIndex");
                if (!IsInteger(ri) || NumOf(ri) < 0 || !(NumOf(Get(s, "time")) >= 0) || !(NumOf(Get(s, "interval")) >= 0))
                    bad(path, "invalid spawn count, timing or route", "PLUGIN_DATA_REQUIRED");
            }
            if (sum > PluginLimits.PLUGIN_SPAWN_TOTAL)
                bad(path, "spawn count sum exceeds " + LevelNum(PluginLimits.PLUGIN_SPAWN_TOTAL), "PLUGIN_DATA_LIMIT");
        }

        static void CheckTimesMap(object bb, string path, Action<string, string, string> bad)
        {
            if (!(bb is Dictionary<string, object> d)) return;
            foreach (var kv in d)
            {
                if (kv.Value is double v && Finite(v) && (kv.Key == "times" || kv.Key.EndsWith("times", StringComparison.Ordinal))
                    && v > PluginLimits.PLUGIN_TIMES_MAX)
                    bad(path + "." + kv.Key, "times exceeds " + LevelNum(PluginLimits.PLUGIN_TIMES_MAX), "PLUGIN_DATA_LIMIT");
            }
        }

        static void CheckBlackboards(object rec, string path, Action<string, string, string> bad)
        {
            if (!(rec is Dictionary<string, object>)) return;
            if (Get(rec, "skills") is List<object> skills)
                for (int i = 0; i < skills.Count; i++)
                    CheckTimesMap(Get(skills[i], "bb"), path + ".skills[" + i + "].bb", bad);
            CheckTimesMap(Get(Get(rec, "talents"), "bb"), path + ".talents.bb", bad);
            var talent = Get(rec, "talent");
            if (talent is Dictionary<string, object>) CheckTimesMap(talent, path + ".talent", bad);
            if (Get(rec, "abilities") is List<object> abilities)
                for (int i = 0; i < abilities.Count; i++)
                    CheckTimesMap(Get(abilities[i], "bb"), path + ".abilities[" + i + "].bb", bad);
        }

        static string LevelNum(double d) => GameLogicShared.JsNum(d);

        static IEnumerable<string> CodePoints(string s)
        {
            for (int i = 0; i < s.Length; i++)
            {
                if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
                {
                    yield return s.Substring(i, 2);
                    i++;
                }
                else yield return s[i].ToString();
            }
        }

        /// <summary>运行期校验：先做结构诊断（原始引用检查假定表形状正确）。</summary>
        public static List<object> CheckData(Dictionary<string, object> data, ValidateOptions opts = null)
        {
            var problems = DataUtils.JsonProblems(data, "data", false);
            void Bad(string path, string message, string code = "PLUGIN_DATA_REQUIRED")
                => problems.Add(DataUtils.Problem(code, path, message));
            void Array(string path, object v)
            {
                if (!(v is List<object>)) Bad(path, "array required");
            }
            foreach (var table in new[]
                     {
                         "config", "chess", "bonds", "garrisons", "items", "bands", "effects", "choices",
                         "enemies", "factions", "waves", "stages", "bosses", "tokens", "backups",
                     })
                if (!(Get(data, table) is Dictionary<string, object>))
                    Bad(table, "data table required");
            if (problems.Count > 0) return problems;
            foreach (var map in DataUtils.RECORD_MAPS)
            {
                var spec = (List<object>)map.Value;
                var key = (string)spec[1];
                foreach (var rec in D(Get(data, map.Key)))
                    if (!(rec.Value is Dictionary<string, object> rd) || !Equals(Get(rd, key), rec.Key))
                        Bad(map.Key + "." + rec.Key, "record must have " + key + " = its map key");
            }
            if (problems.Count > 0) return problems;

            void AddSkillSpec(object spec, string p)
            {
                foreach (var sp in PluginSkillSpec.ValidateSkillSpec(spec, p))
                    problems.Add(DataUtils.Problem(sp.code, sp.path, sp.message));
            }

            void CheckSkills(Dictionary<string, object> rec, string at, bool defaults, string ownerPath)
            {
                var stats = Get(rec, "stats") as Dictionary<string, object>;
                bool okStats = stats != null;
                if (okStats)
                    foreach (var k in new[] { "maxHp", "atk", "def", "res", "aspd", "bat", "blockCnt", "cost", "respawnTime" })
                        if (!(Get(stats, k) is double sd) || !Finite(sd)) { okStats = false; break; }
                if (!okStats || !(NumOf(Get(stats, "maxHp")) > 0) || !(NumOf(Get(stats, "bat")) > 0))
                    Bad(at + ".stats", "numeric core stats and positive maxHp/bat required");
                if (!PluginSkillSpec.MatchesSchema(Get(rec, "rangeGrid"), PluginSkillSpec.GRID_SCHEMA))
                    Bad(at + ".rangeGrid", "range grid required");
                if (!(Get(rec, "trait") is Dictionary<string, object>) || !(Get(rec, "talents") is List<object>))
                    Bad(at, "trait and talents required");
                var skills = Get(rec, "skills") as List<object>;
                if (skills == null || skills.Count == 0)
                {
                    Bad(at + ".skills", "skills required");
                    return;
                }
                var seen = new List<object>();
                foreach (var sObj in skills)
                {
                    var s = sObj as Dictionary<string, object>;
                    var idx = Get(s, "index");
                    if (s == null || !(Get(s, "skillId") is string) || !IsInteger(idx)
                        || seen.Any(x => Equals(x, idx)) || !(Get(s, "bb") is Dictionary<string, object>))
                        Bad(at + ".skills", "skill id, unique index and blackboard required");
                    seen.Add(idx);
                    if (s != null && (!new[] { "MANUAL", "AUTO", "PASSIVE" }.Contains(Get(s, "skillType") as string)
                        || !new[]
                        {
                            "INCREASE_WITH_TIME", "INCREASE_WHEN_ATTACK", "INCREASE_WHEN_TAKEN_DAMAGE", "ON_DEPLOY",
                        }.Contains(Get(s, "spType") as string)
                        || !new[] { "duration", "spCost", "initSp" }.All(k => Get(s, k) is double x && Finite(x))))
                        Bad(at + ".skills", "invalid skill kind, SP type or numeric field");
                    if (Json.Truthy(Get(s, "skillSpec")))
                        AddSkillSpec(Get(s, "skillSpec"), at + ".skills.skillSpec");
                }
                if (defaults && (skills.Count(s => Equals(Get(s, "isDefault"), true)) != 1
                    || !Equals(Get(skills.FirstOrDefault(s => Json.Truthy(Get(s, "isDefault"))), "skillId"),
                        Get(Get(rec, "skill"), "skillId"))))
                    Bad(at, "exactly one default equal to skill required", "PLUGIN_RECORD_SKILLS");
                if (defaults && Json.Truthy(Get(rec, "skill")))
                {
                    var copy = new Dictionary<string, object>(
                        skills.FirstOrDefault(s => Json.Truthy(Get(s, "isDefault"))) as Dictionary<string, object>
                        ?? EMPTY, StringComparer.Ordinal);
                    copy.Remove("isDefault");
                    if (Notices.Stringify(copy) != Notices.Stringify(Get(rec, "skill")))
                    {
                        // 属性顺序不是技能的语义字段。
                        if (Identity.CanonicalJson(copy) != Identity.CanonicalJson(Get(rec, "skill")))
                            Bad(at, "skill differs from default skills[] entry", "PLUGIN_RECORD_SKILLS");
                    }
                }
                if (Get(rec, "skillSpec") != null) AddSkillSpec(Get(rec, "skillSpec"), at + ".skillSpec");
                if (Get(rec, "talentMods") != null && !PluginSkillSpec.MatchesSchema(Get(rec, "talentMods"), PluginSkillSpec.MODS_SCHEMA))
                    Bad(at, "invalid talentMods", "PLUGIN_SKILL_SPEC");
                if (Get(rec, "kitRef") != null && Get(rec, "talentMods") != null)
                    Bad(at, "talentMods belong with a JSON SkillSpec, not kitRef", "PLUGIN_SKILL_SPEC");
                if (Get(rec, "dsl") != null)
                {
                    Dictionary<string, object> checkedDsl;
                    if (opts?.validateDsl != null)
                        checkedDsl = opts.validateDsl(Get(rec, "dsl"), KitShared.M("bounds", true));
                    else
                        checkedDsl = KitShared.M("ok", false, "problems", new List<object>
                        {
                            KitShared.M("code", "PLUGIN_DSL_SHAPE", "path", "",
                                "zh", "a DSL record needs the content-set builder to check it (no validator given)"),
                        });
                    if (!Json.Truthy(Get(checkedDsl, "ok")))
                    {
                        foreach (var pObj in Get(checkedDsl, "problems") as List<object> ?? new List<object>())
                        {
                            var p = pObj as Dictionary<string, object> ?? EMPTY;
                            var pp = Get(p, "path") as string;
                            Bad(string.IsNullOrEmpty(pp) ? at : at + "." + pp,
                                (string)Get(p, "zh"), (string)Get(p, "code"));
                        }
                    }
                    else if (!(Get(rec, "pluginId") is string pid) || pid.Length == 0)
                        Bad(at + ".pluginId", "DSL record needs the contributing plugin id", "PLUGIN_DSL_PLUGIN_ID");
                    else if (Get(Get(rec, "dsl"), "pluginId") != null
                             && !Equals(Get(Get(rec, "dsl"), "pluginId"), pid))
                        Bad(at + ".pluginId", "spec pluginId differs from the record pluginId", "PLUGIN_DSL_PLUGIN_ID");
                    else if (opts?.owners != null && !Equals(opts.owners(ownerPath), pid))
                        Bad(at + ".pluginId", "pluginId is not the plugin that contributed this record", "PLUGIN_DSL_PLUGIN_ID");
                }
                if (Get(rec, "kitRef") != null
                    && (!(Get(rec, "kitRef") is string) || (opts?.kitExists != null && !opts.kitExists(Get(rec, "kitRef")))))
                    Bad(at, "unknown official kitRef", "PLUGIN_KIT_REF");
            }

            foreach (var kv in D(Get(data, "chess")))
            {
                var id = kv.Key;
                var c = kv.Value as Dictionary<string, object> ?? EMPTY;
                foreach (var k in new[] { "bonds", "garrisonIds", "tokens" }) Array("chess." + id + "." + k, Get(c, k));
                var a = Get(D(Get(data, "chess")), S(Get(c, "baseId"))) as Dictionary<string, object>;
                var b = Get(D(Get(data, "chess")), S(Get(c, "goldenId"))) as Dictionary<string, object>;
                if (!Equals(Get(c, "chessId"), id)
                    || (!Equals(id, Get(c, "baseId")) && !Equals(id, Get(c, "goldenId")))
                    || a == null || b == null || ReferenceEquals(a, b)
                    || !Equals(Get(a, "chessId"), Get(c, "baseId")) || !Equals(Get(b, "chessId"), Get(c, "goldenId"))
                    || !Equals(Get(a, "baseId"), Get(c, "baseId")) || !Equals(Get(b, "baseId"), Get(c, "baseId"))
                    || !Equals(Get(a, "goldenId"), Get(c, "goldenId")) || !Equals(Get(b, "goldenId"), Get(c, "goldenId"))
                    || Json.Truthy(Get(a, "isGolden")) || !Json.Truthy(Get(b, "isGolden"))
                    || !Equals(Get(a, "charId"), Get(b, "charId")) || !Equals(Get(a, "tier"), Get(b, "tier"))
                    || !Equals(Get(c, "isGolden"), Equals(id, Get(c, "goldenId")))
                    || !Equals(Get(a, "upgradeChessId"), Get(b, "chessId"))
                    || Get(b, "upgradeChessId") != null)
                    Bad(id, "inconsistent normal/elite pair", "PLUGIN_DATA_PAIR");
                if (!Json.Truthy(Get(c, "isDiy")))
                    CheckSkills(c, "chess." + id, true, "chess." + id);
            }
            foreach (var kv in D(Get(Get(data, "backups"), "units")))
            {
                var id = kv.Key;
                var u = kv.Value as Dictionary<string, object>;
                if (u == null || !(Get(u, "forms") is Dictionary<string, object>))
                {
                    Bad(id, "unit forms required");
                    continue;
                }
                foreach (var fk in (Dictionary<string, object>)Get(u, "forms"))
                {
                    var f = fk.Value as Dictionary<string, object> ?? EMPTY;
                    var merged = new Dictionary<string, object>(f, StringComparer.Ordinal);
                    foreach (var k in new[] { "kitRef", "skillSpec", "talentMods", "dsl", "pluginId" })
                        if (f.ContainsKey(k) || u.ContainsKey(k))
                            merged[k] = Get(f, k) ?? Get(u, k);
                    CheckSkills(merged, id + "@" + fk.Key, false, "units." + id);
                }
            }
            foreach (var kv in D(Get(data, "bonds")))
                foreach (var k in new[] { "members", "thresholds" })
                    Array("bonds." + S(Get(kv.Value, "bondId")) + "." + k, Get(kv.Value, k));
            foreach (var kv in D(Get(data, "waves")))
            {
                var w = kv.Value as Dictionary<string, object> ?? EMPTY;
                var wid = S(Get(w, "id"));
                foreach (var k in new[] { "routes", "spawns", "extraRoutes" }) Array("waves." + wid + "." + k, Get(w, k));
                foreach (var k in new[] { "branches", "overrides" })
                    if (!(Get(w, k) is Dictionary<string, object>)) Bad(wid + "." + k, "object required");
                if (Get(w, "spawns") is List<object> spawns) CheckSpawnBudget(spawns, "waves." + wid + ".spawns", Bad);
                foreach (var bn in D(Get(w, "branches")))
                {
                    if (!(bn.Value is List<object> phases))
                    {
                        Bad(wid + ".branches." + bn.Key, "array required");
                        continue;
                    }
                    for (int i = 0; i < phases.Count; i++)
                    {
                        if (!(phases[i] is List<object> phase)) Bad(wid + ".branches." + bn.Key + "[" + i + "]", "array required");
                        else CheckSpawnBudget(phase, "waves." + wid + ".branches." + bn.Key + "[" + i + "]", Bad);
                    }
                }
                foreach (var r in A(Get(w, "routes")).Concat(A(Get(w, "extraRoutes"))))
                    foreach (var k in new[] { "start", "end" })
                    {
                        if (!(Get(r, k) is List<object> pair) || pair.Count != 2 || !pair.All(IsInteger))
                            Bad(wid, "route start/end must be tile coordinates");
                    }
            }
            foreach (var kv in D(Get(data, "stages")))
            {
                var s = kv.Value as Dictionary<string, object> ?? EMPTY;
                var sid = S(Get(s, "id"));
                Array(sid + ".rows", Get(s, "rows"));
                var rows = Get(s, "rows") as List<object>;
                var tiles = Get(s, "tiles") as Dictionary<string, object>;
                if (tiles == null || rows == null
                    || !rows.All(r => r is string rs && CodePoints(rs).All(g => tiles.ContainsKey(g))))
                    Bad(sid, "unknown tile glyph");
            }
            if (!(Get(Get(data, "config"), "modes") is Dictionary<string, object>)
                || !(Get(Get(data, "config"), "economy") is Dictionary<string, object>)
                || !(Get(Get(Get(data, "config"), "unite"), "templates") is Dictionary<string, object>)
                || !(Get(Get(Get(data, "backups"), "diy"), "slots") is Dictionary<string, object>)
                || !(Get(Get(Get(data, "backups"), "diy"), "operators") is Dictionary<string, object>)
                || !(Get(Get(Get(data, "backups"), "diy"), "ownedPool") is List<object>)
                || !(Get(Get(data, "factions"), "entries") is Dictionary<string, object>)
                || !(Get(Get(data, "choices"), "pools") is Dictionary<string, object>)
                || !(Get(Get(Get(data, "choices"), "cards"), "bounty") is List<object>))
                Bad("data", "missing config, backups, factions or choices fields");
            foreach (var mv in D(Get(Get(data, "config"), "modes")).Values)
            {
                var m = mv as Dictionary<string, object> ?? EMPTY;
                if (!(Get(m, "rounds") is Dictionary<string, object>)) Bad(S(Get(m, "modeId")), "rounds required");
                foreach (var k in new[] { "stages", "activeBondIds", "inactiveBondIds" })
                    Array("modes." + S(Get(m, "modeId")) + "." + k, Get(m, k));
            }
            foreach (var kv in D(Get(data, "enemies")))
            {
                var e = kv.Value as Dictionary<string, object> ?? EMPTY;
                var ek = S(Get(e, "key"));
                if (!(Get(e, "stats") is Dictionary<string, object>)) Bad(ek, "enemy stats required");
                if (Get(e, "skills") != null && !(Get(e, "skills") is List<object>))
                    Bad(ek + ".skills", "skills must be an array", "PLUGIN_DATA_TYPE");
                if (Get(e, "talents") != null && !(Get(e, "talents") is Dictionary<string, object>))
                    Bad(ek + ".talents", "talents must be an object", "PLUGIN_DATA_TYPE");
                CheckBlackboards(e, ek, Bad);
            }
            foreach (var kv in D(Get(data, "waves")))
                foreach (var ov in D(Get(kv.Value, "overrides")))
                    CheckBlackboards(ov.Value, "waves." + S(Get(kv.Value, "id")) + ".overrides." + ov.Key, Bad);
            foreach (var kv in D(Get(data, "effects")))
                foreach (var b in A(Get(kv.Value, "buffs")))
                    if (PluginLimits.PLUGIN_GAIN_COUNT_KEYS.Contains(S(Get(b, "key")))
                        && Get(Get(b, "bb"), "count") is double count && Finite(count)
                        && count > PluginLimits.PLUGIN_GAIN_COUNT_MAX)
                        Bad(S(Get(kv.Value, "effectId")) + "." + S(Get(b, "key")),
                            "gain count exceeds " + LevelNum(PluginLimits.PLUGIN_GAIN_COUNT_MAX), "PLUGIN_DATA_LIMIT");
            // 对官方表的系统性上限：即使先前的上限已报，也照样跑。
            if (opts?.vanilla != null)
                OfficialBounds.AppendOfficialBounds(data, opts.vanilla, (p, message, code) => Bad(p, message, code));
            if (problems.Count > 0) return problems;
            try
            {
                foreach (var message in ValidateReferences(data, false))
                    Bad("data", (string)message, "PLUGIN_DATA_REFERENCE");
            }
            catch (Exception e)
            {
                Bad("data", "malformed nested data: " + e.Message, "PLUGIN_DATA_REQUIRED");
            }
            foreach (var file in new[] { "items", "bands", "enemies" })
                foreach (var kv in D(Get(data, file)))
                {
                    if (Get(kv.Value, "effectRef") == null) continue;
                    var src = opts?.vanilla ?? data;
                    var baseRec = Get(Get(src, file), S(Get(kv.Value, "effectRef"))) as Dictionary<string, object>;
                    if (baseRec == null || Get(baseRec, "effectRef") != null)
                        Bad(file + "." + kv.Key, "effectRef must name an official record", "PLUGIN_EFFECT_REF");
                }
            if (opts?.vanilla != null)
            {
                var vanillaGarrisons = D(Get(opts.vanilla, "garrisons"));
                var vanillaEffects = D(Get(opts.vanilla, "effects"));
                var garKeys = new HashSet<string>(vanillaGarrisons.Values.Select(g => S(Get(g, "effectKey"))),
                    StringComparer.Ordinal);
                var buffKeys = new HashSet<string>(
                    vanillaEffects.Values.SelectMany(e => A(Get(e, "buffs"))).Select(b => S(Get(b, "key"))),
                    StringComparer.Ordinal);
                foreach (var kv in D(Get(data, "garrisons")))
                    if (!vanillaGarrisons.ContainsKey(kv.Key) && !garKeys.Contains(S(Get(kv.Value, "effectKey"))))
                        Bad(kv.Key, "unknown garrison effectKey", "PLUGIN_EFFECT_REF");
                foreach (var kv in D(Get(data, "effects")))
                    if (!vanillaEffects.ContainsKey(kv.Key))
                        foreach (var b in A(Get(kv.Value, "buffs")))
                            if (!buffKeys.Contains(S(Get(b, "key"))))
                                Bad(kv.Key, "unknown effect buff key", "PLUGIN_EFFECT_REF");
            }
            foreach (var mv in D(Get(Get(data, "config"), "modes")).Values)
            {
                var m = mv as Dictionary<string, object> ?? EMPTY;
                foreach (var id in A(Get(m, "inactiveEnemyKeys")))
                    if (!D(Get(data, "enemies")).ContainsKey(S(id)))
                        Bad(S(Get(m, "modeId")), "unknown enemy " + S(id), "PLUGIN_DATA_REFERENCE");
                foreach (var id in D(Get(m, "bossWeights")).Keys.Concat(D(Get(m, "hiddenBossWeights")).Keys))
                    if (!D(Get(data, "bosses")).ContainsKey(id))
                        Bad(S(Get(m, "modeId")), "unknown boss " + id, "PLUGIN_DATA_REFERENCE");
            }
            return problems;
        }

        /// <summary>形状错误的插件图总是给出诊断；它不能中断注册表 / 房间请求。</summary>
        public static List<object> ValidateData(Dictionary<string, object> data, ValidateOptions opts = null)
        {
            try
            {
                return CheckData(data, opts);
            }
            catch (Exception e)
            {
                return new List<object>
                {
                    DataUtils.Problem("PLUGIN_DATA_REQUIRED", "data", "malformed nested data: " + e.Message),
                };
            }
        }
    }
}
