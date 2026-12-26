using System.Globalization;
using System.Text.RegularExpressions;
using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/studio/gameData.js` 的官方表读取面（`officialOperator` / `numericFields`）、
    /// `presentationData.js` 的 `officialEffects`、`authoring.js` 的 `details`，以及 `dslExamples.js` 的 `dslExample`。
    /// </summary>
    internal sealed class StudioAuthoring
    {
        readonly string _root;
        readonly StudioTargets.Index _index;
        readonly object _lock = new();
        Dictionary<string, object> _data;

        public StudioAuthoring(string root, StudioTargets.Index index)
        {
            _root = root;
            _index = index;
        }

        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;
        static List<object> Arr(object v) => v as List<object>;
        static object Get(Dictionary<string, object> o, string k)
            => o != null && o.TryGetValue(k, out var v) ? v : null;
        static bool Truthy(object v) => Json.Truthy(v);
        static double Num(object v) => v is double d ? d : 0;

        static Dictionary<string, object> D(params object[] kv)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }

        /// <summary>`official()`：整台安装的数据表只读一次。</summary>
        Dictionary<string, object> Official()
        {
            lock (_lock)
                return _data ??= StudioData.Read(Path.Combine(_root, "data"));
        }

        /// <summary>向导模板的 `data`（`createPlugin` 的 `readStudioData`）：同一份只读一次的表。</summary>
        public Dictionary<string, object> OfficialData() => Official();

        /// <summary>`authoring.validate(spec)`：`rememberOfficialBounds(official())` 之后对 spec 做结构 + 官方上限检查。</summary>
        public Dictionary<string, object> ValidateSpec(object specRaw)
        {
            OfficialBounds.Install(OfficialBounds.Remember(Official()));
            var (ok, problems) = Stronghold.Sim.DslValidate.Validate(
                specRaw as Dictionary<string, object>, true);
            var list = new List<object>();
            foreach (var p in problems) list.Add(D("code", p.code, "path", p.path, "zh", p.zh));
            return D("ok", ok, "problems", list);
        }

        // ---- gameData.js officialOperator ------------------------------------------------

        /// <summary>`officialOperator(data, key)`：官方干员的普通与精英两条记录。</summary>
        public static Dictionary<string, object> OfficialOperator(Dictionary<string, object> data, string key)
        {
            key = key ?? "char_102_texas";
            var chess = Obj(Get(data, "chess")) ?? new Dictionary<string, object>();
            Dictionary<string, object> normal = null;
            foreach (var v in chess.Values)
            {
                var c = Obj(v);
                if (c == null || Truthy(Get(c, "isGolden")) || Truthy(Get(c, "isDiy"))) continue;
                if (Equals(Get(c, "charId"), key)) { normal = c; break; }
            }
            if (normal != null)
            {
                var elite = normal.TryGetValue("goldenId", out var gid) && chess.TryGetValue(gid as string ?? "", out var gv)
                    ? Obj(gv) ?? normal : normal;
                return D("normal", normal, "elite", elite);
            }
            var unit = Obj(Get(Obj(Get(data, "backups")), "units")) is var units
                ? Obj(Get(units, key)) : null;
            var forms = Obj(Get(unit, "forms"));
            if (forms != null && forms.Count > 0)
            {
                var list = new List<object>(forms.Values);
                var fallbackBond = Get(Obj(Get(Obj(Get(data, "config")), "economy")), "fallbackBondId");
                Dictionary<string, object> Rec(object formObj)
                {
                    var outp = new Dictionary<string, object>(unit, StringComparer.Ordinal);
                    var f = Obj(formObj);
                    if (f != null) foreach (var kv in f) outp[kv.Key] = kv.Value;
                    var sl = Arr(Get(f, "skills"));
                    if (sl != null && sl.Count > 0) outp["skill"] = sl[0];
                    else outp.Remove("skill");
                    if (f != null && f.ContainsKey("skills")) outp["skills"] = f["skills"];
                    else outp.Remove("skills");
                    outp["bonds"] = new List<object> { fallbackBond };
                    outp["tier"] = 1.0;
                    return outp;
                }
                return D("normal", Rec(list[0]), "elite", Rec(list[list.Count - 1]));
            }
            throw new StudioError("PLUGIN_STUDIO_TARGET", 400,
                new Dictionary<string, object>(StringComparer.Ordinal) { ["target"] = key });
        }

        // ---- gameData.js numericFields ---------------------------------------------------

        static readonly string[] NumericRoots = { "stats", "bb", "blackboard" };

        /// <summary>`numericFields(data, target)`：这个目标可编辑的数值字段（带官方上下限）。</summary>
        public static List<object> NumericFields(Dictionary<string, object> data, Dictionary<string, object> target)
        {
            // `rememberOfficialBounds(data)`：同一份表不重复扫描，并安装为当前快照。
            OfficialBounds.Install(OfficialBounds.Remember(data));
            string kind = Get(target, "kind") as string;
            string key = Get(target, "key") as string;
            var outp = new List<object>();
            var records = new List<KeyValuePair<string, object>>();
            if (kind == "operator")
            {
                foreach (var kv in Obj(Get(data, "chess")) ?? new Dictionary<string, object>())
                    if (Obj(kv.Value) is Dictionary<string, object> c && Equals(Get(c, "charId"), key) && !Truthy(Get(c, "isDiy")))
                        records.Add(kv);
            }
            else
            {
                string table = kind == "enemy" ? "enemies" : kind == "bond" ? "bonds" : kind == "item" ? "items" : null;
                foreach (var kv in (table != null ? Obj(Get(data, table)) : null) ?? new Dictionary<string, object>())
                {
                    var r = Obj(kv.Value);
                    if (r == null) continue;
                    if (kv.Key == key || Equals(Get(r, "key"), key) || Equals(Get(r, "bondId"), key)
                        || Equals(Get(r, "iconId"), key) || Equals(Get(r, "trapId"), key))
                        records.Add(kv);
                }
            }
            string file = kind == "operator" ? "chess" : kind == "enemy" ? "enemies" : kind == "bond" ? "bonds" : kind == "item" ? "items" : null;
            foreach (var kv in records)
            {
                var rec = Obj(kv.Value);
                Walk(rec, rec, new List<object>(), false, file, kv.Key, outp);
            }
            return outp;
        }

        static bool IsIndexable(object v) => v is Dictionary<string, object> || v is List<object>;

        static object IndexGet(object node, object index)
        {
            if (node is List<object> list && index is double d)
            {
                int i = (int)d;
                return i >= 0 && i < list.Count ? list[i] : null;
            }
            if (node is Dictionary<string, object> dict && index is string s)
                return Get(dict, s);
            return null;
        }

        static void Walk(Dictionary<string, object> rec, object node, List<object> at, bool numeric,
            string file, string id, List<object> outp)
        {
            if (node is Dictionary<string, object> dict)
            {
                foreach (var kv in dict)
                {
                    if (kv.Key == "skill" && rec != null && rec.TryGetValue("skills", out var skills) && skills is List<object>) continue;
                    var p = new List<object>(at) { kv.Key };
                    bool enabled = numeric || Array.IndexOf(NumericRoots, kv.Key) >= 0;
                    if (kv.Value is double value && numeric)
                        Emit(rec, dict, at, p, kv.Key, value, file, id, outp);
                    else if (IsIndexable(kv.Value))
                        Walk(rec, kv.Value, p, enabled, file, id, outp);
                }
                return;
            }
            if (node is List<object> arr)
            {
                for (int i = 0; i < arr.Count; i++)
                {
                    var p = new List<object>(at) { (double)i };
                    bool enabled = numeric || Array.IndexOf(NumericRoots, i.ToString(CultureInfo.InvariantCulture)) >= 0;
                    if (arr[i] is double value && numeric)
                        Emit(rec, arr, at, p, i.ToString(CultureInfo.InvariantCulture), value, file, id, outp);
                    else if (IsIndexable(arr[i]))
                        Walk(rec, arr[i], p, enabled, file, id, outp);
                }
            }
        }

        static void Emit(Dictionary<string, object> rec, object node, List<object> at, List<object> p, string key,
            double value, string file, string id, List<object> outp)
        {
            bool bb = at.Contains("bb") || at.Contains("blackboard");
            object bbKey;
            if (node is List<object>) bbKey = null;
            else if (key == "value" && Get(node as Dictionary<string, object>, "key") is string nk) bbKey = nk;
            else bbKey = key;
            var mirrors = new List<object>();
            if (at.Count >= 2 && Equals(at[0], "skills")
                && IndexGet(Get(rec, "skills"), at[1]) is Dictionary<string, object> skillRec
                && Equals(Get(skillRec, "skillId"), Get(Obj(Get(rec, "skill")), "skillId")))
            {
                var mirror = new List<object> { "skill" };
                mirror.AddRange(p.Skip(2));
                mirrors.Add(mirror);
            }
            var o = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["key"] = Wire.Stringify(new List<object> { file, id, p }),
                ["file"] = file,
                ["id"] = id,
                ["path"] = p,
                ["mirrors"] = mirrors,
            };
            if (rec != null && rec.TryGetValue("name", out var name)) o["name"] = name;
            o["original"] = value;
            if (bb)
                foreach (var kv in OfficialBounds.OfficialBbRange(bbKey ?? "")) o[kv.Key] = kv.Value;
            else
            {
                o["max"] = 1e9;
                o["min"] = -1e9;
                o["positiveMin"] = 0.0;
                o["officialMax"] = null;
            }
            o["bounded"] = bb;
            outp.Add(o);
        }

        // ---- presentationData.js officialEffects -----------------------------------------

        static readonly Regex FxIdShape = new("^[a-z0-9][a-z0-9_-]{0,95}$", RegexOptions.Compiled);
        static readonly HashSet<string> FxReserved = new(StringComparer.Ordinal) { "constructor", "prototype", "__proto__" };

        /// <summary>`pluginFormat.js fxId`。</summary>
        public static bool FxId(object v) => v is string s && FxIdShape.IsMatch(s) && !FxReserved.Contains(s);

        /// <summary>`officialEffects(publicDir)`：本地效果索引里可用的单位与技能。</summary>
        public List<object> OfficialEffects()
        {
            var outp = new List<object>();
            try
            {
                string file = Path.Combine(_root, "public", "assets", "local", "fx", "index.json");
                var info = new FileInfo(file);
                if (!info.Exists || info.Length > 16L * 1024 * 1024) return outp;
                if (!(Json.Parse(File.ReadAllText(file)) is Dictionary<string, object> index)) return outp;
                if (!Equals(Get(index, "format"), "fx-index") || !(Get(index, "version") is double ver && ver == 3)) return outp;
                foreach (var kv in Obj(Get(index, "units")) ?? new Dictionary<string, object>())
                {
                    var unit = Obj(kv.Value);
                    if (!FxId(kv.Key) || !Equals(Get(unit, "kind"), "char")) continue;
                    var skills = new List<object>();
                    foreach (var sk in (Obj(Get(unit, "skills")) ?? new Dictionary<string, object>()).Keys)
                        if (FxId(sk)) skills.Add(sk);
                    outp.Add(D("key", kv.Key, "skills", skills));
                }
            }
            catch (Exception) { /* 没有本地效果索引 */ }
            return outp;
        }

        // ---- authoring.js details --------------------------------------------------------

        static Dictionary<string, object> DefaultOperatorTarget()
            => D("kind", "operator", "key", "char_102_texas");

        static List<object> SkillsOf(Dictionary<string, object> rec)
        {
            var skills = Arr(Get(rec, "skills"));
            if (skills != null && skills.Count > 0) return skills;
            return new List<object> { Get(rec, "skill") };
        }

        /// <summary>`authoring.details(template, target)`：向导要的整份材料。</summary>
        public Dictionary<string, object> Details(string template, string targetSpec)
        {
            var (targets, _) = _index.Get();
            var t = StudioTargets.TargetOf(targets, targetSpec ?? "");
            var d = Official();
            if (template == "fx")
            {
                string key = Get(t, "key") as string ?? "char_102_texas";
                var source = OfficialOperator(d, key);
                var normalSkills = SkillsOf(Obj(Get(source, "normal")));
                var eliteSkills = SkillsOf(Obj(Get(source, "elite")));
                var units = new List<object>();
                foreach (var u in OfficialEffects())
                {
                    var uo = Obj(u);
                    string uk = Get(uo, "key") as string;
                    object name = uk;
                    foreach (var cand in targets)
                    {
                        if (Equals(Get(cand, "kind"), "operator") && Equals(Get(cand, "key"), uk))
                        {
                            var n = Get(cand, "name");
                            name = Truthy(n) ? n : uk;
                            break;
                        }
                    }
                    var o = new Dictionary<string, object>(uo, StringComparer.Ordinal) { ["kind"] = "operator", ["name"] = name };
                    units.Add(o);
                }
                var slots = new List<object>();
                int count = Math.Max(normalSkills.Count, eliteSkills.Count);
                for (int i = 0; i < count; i++)
                {
                    var pick = i < normalSkills.Count && Truthy(normalSkills[i]) ? normalSkills[i]
                        : i < eliteSkills.Count && Truthy(eliteSkills[i]) ? eliteSkills[i] : null;
                    object name = "";
                    var pickObj = Obj(pick);
                    if (pickObj != null)
                    {
                        if (Truthy(Get(pickObj, "name"))) name = Get(pickObj, "name");
                        else if (Truthy(Get(pickObj, "skillId"))) name = Get(pickObj, "skillId");
                    }
                    slots.Add(D("id", i.ToString(CultureInfo.InvariantCulture), "name", "S" + (i + 1) + ": " + name));
                }
                return D("units", units, "slots", slots);
            }
            if (StudioGameplayModel.IsGameplay(template))
            {
                var defaults = StudioGameplayModel.Defaults(template, "draft-plugin");
                if (template == "trait" && t != null) defaults["charId"] = Get(t, "key");
                if (template == "item" && t != null)
                {
                    string baseId = null;
                    foreach (var v in (Obj(Get(d, "items")) ?? new Dictionary<string, object>()).Values)
                    {
                        var r = Obj(v);
                        if (r == null || Truthy(Get(r, "isGolden"))) continue;
                        if (Equals(Get(r, "id"), Get(t, "key")) || Equals(Get(r, "iconId"), Get(t, "key")))
                        { baseId = Get(r, "id") as string; break; }
                    }
                    if (Truthy(baseId)) defaults["base"] = baseId;
                }
                OfficialBounds.Install(OfficialBounds.Remember(d));
                var keys = new List<string>();
                foreach (var v in (Obj(Get(d, "items")) ?? new Dictionary<string, object>()).Values)
                {
                    var r = Obj(v);
                    foreach (var b in Arr(Get(r, "buffs")) ?? new List<object>())
                    {
                        foreach (var bk in (Obj(Get(Obj(b), "bb")) ?? new Dictionary<string, object>()).Keys)
                            if (!keys.Contains(bk)) keys.Add(bk);
                    }
                }
                var bounds = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var k in keys) bounds[k] = OfficialBounds.OfficialBbRange(k);
                var dslBounds = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var k in Stronghold.Sim.PluginSkillSpec.MOD_KEYS)
                {
                    var spec = Stronghold.Sim.DslBounds.BoundForPath("mods." + k);
                    dslBounds[k] = spec.HasValue ? Limits.BbCap(spec.Value.Value) : Limits.BbCap("atk");
                }
                return D("defaults", defaults, "items", Get(d, "items"), "bounds", bounds, "dslBounds", dslBounds);
            }
            if (template == "numbers")
                return D("fields", NumericFields(d, t ?? DefaultOperatorTarget()));
            if (template == "operator" || template == "dsl")
            {
                var source = OfficialOperator(d, Get(t, "key") as string ?? "char_102_texas");
                var branches = new List<object>();
                var seen = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var v in (Obj(Get(d, "chess")) ?? new Dictionary<string, object>()).Values)
                {
                    var r = Obj(v);
                    if (r == null) continue;
                    object sp = Get(r, "subProfessionId");
                    string mk = sp is string sps ? sps : "\u0000undefined";
                    var branch = D("id", sp);
                    if (r.ContainsKey("profession")) branch["profession"] = r["profession"];
                    branch["name"] = Truthy(Get(r, "subProfessionName")) ? Get(r, "subProfessionName") : sp;
                    seen[mk] = branch;
                }
                foreach (var v in seen.Values) branches.Add(v);
                var bonds = new List<object>();
                foreach (var kv in Obj(Get(d, "bonds")) ?? new Dictionary<string, object>())
                {
                    var b = D("id", kv.Key);
                    if (Obj(kv.Value) != null && Obj(kv.Value).ContainsKey("name")) b["name"] = Obj(kv.Value)["name"];
                    bonds.Add(b);
                }
                return D("source", source, "branches", branches, "bonds", bonds);
            }
            var modes = new List<object>();
            foreach (var v in (Obj(Get(Obj(Get(d, "config")), "modes")) ?? new Dictionary<string, object>()).Values)
            {
                var m = Obj(v);
                if (m == null || !Truthy(Get(m, "inScope"))) continue;
                modes.Add(D("id", Get(m, "modeId"), "name", Get(m, "name")));
            }
            return D("modes", modes);
        }

        // ---- dslExamples.js dslExample ---------------------------------------------------

        /// <summary>原版 `EXAMPLES` 的 JSON（`__ID__` 由调用者的 id 替换；键序就是 `clone` 之后的键序）。</summary>
        static readonly Dictionary<string, (string CharId, string Json)> Examples = new(StringComparer.Ordinal)
        {
            ["demo"] = ("char_199_yak", """
{"dsl":1,"skill":{"kind":"passive","mods":{"atkPct":0.5}},"pluginId":"__ID__"}
"""),
            ["skgoat"] = ("char_183_skgoat", """
{"dsl":1,"pluginId":"__ID__","skill":{"kind":"duration","mods":{"atkPct":{"bb":"atk"}}}}
"""),
            ["inside"] = ("char_498_inside", """
{"dsl":1,"pluginId":"__ID__","skill":{"kind":"ammo","ammo":{"bb":"attack@trigger_time"},"mods":{"atkPct":{"bb":"atk"},"batPct":{"batMod":{"bb":"base_attack_time"}},"taunt":-1},"targeting":{"priority":"ranged"}}}
"""),
            ["texas"] = ("char_102_texas", """
{"dsl":1,"pluginId":"__ID__","skill":{"kind":"instant","targeting":{"rangeGrid":"skill","noRangeExtend":true},"on":{"start":[{"dp":{"amount":{"bb":"cost"},"fx":true}},{"fx":{"kind":"aoe","radius":2,"skill":"swordRain"}},{"damage":{"target":"enemiesInRange","times":2,"type":"arts","isSkill":true,"tags":["skill"],"amount":{"mul":[{"stat":"atk"},{"bb":"atk_scale"}]},"then":[{"status":{"target":"target","key":"stun","duration":{"bb":"stun"}}}]}}]}},"talents":[{"when":"battleStart","do":[{"dp":{"amount":{"talent":[0,"cost"]},"fx":false}}]}]}
"""),
            ["kazema"] = ("char_4016_kazema", """
{"dsl":1,"pluginId":"__ID__","skill":{"kind":"duration","mods":{"atkPct":{"bb":"atk"}},"on":{"start":[{"damage":{"target":"self","lose":true,"minRemain":1,"amount":{"mul":[{"stat":"hp"},{"bb":"hp_ratio"}]}}},{"spawnToken":{"token":{"override":true,"match":["shadow","doll"],"fallback":"token_10022_kazema_shadow"},"tile":"around","mem":"doll","fx":true}},{"fx":{"kind":"aoe","at":"lastSpawn","radius":1.5,"skill":"origami"}},{"damage":{"target":{"enemiesInRadius":1,"at":"lastSpawn","shape":"chebyshev","includeStealth":true},"from":"lastSpawn","type":"arts","isSkill":true,"canDodge":false,"tags":["talent"],"amount":{"mul":[{"stat":"atk","of":"lastSpawn"},{"talent":[0,"damage_scale"]}]}}}]}}}
"""),
            ["lmlee"] = (null, """
{"dsl":1,"meta":{"on":[{"when":"income","if":{"round":1},"do":[{"funds":{"amount":0,"setIncome":true}}]},{"when":"income","if":{"round":2},"do":[{"funds":{"amount":0,"setIncome":true}}]},{"when":"income","if":{"round":3},"do":[{"funds":{"amount":15,"setIncome":true}}]}],"key":"effect:__ID__:income"},"pluginId":"__ID__"}
"""),
        };

        /// <summary>`dslExample(name, id)`：五个起点之一（`clone` 之后写上 pluginId；meta 的 key 也由 id 生成）。</summary>
        public static Dictionary<string, object> DslExample(string name, string id)
        {
            if (name == null || !Examples.TryGetValue(name, out var ex))
                throw new StudioError("PLUGIN_STUDIO_REQUEST", 400,
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["detail"] = "unknown DSL example" });
            var spec = Json.Parse(ex.Json.Replace("__ID__", id)) as Dictionary<string, object>;
            return D("charId", ex.CharId, "spec", spec);
        }
    }
}
