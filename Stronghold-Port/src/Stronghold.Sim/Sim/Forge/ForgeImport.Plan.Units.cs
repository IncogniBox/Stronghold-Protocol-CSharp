// Stronghold.Sim / Forge/ForgeImport.Plan.Units.cs
//
// `planForgeImport` 第二段之一（原工程 forgeImport.js 1520–2071 行）：
//   * gameplay 记录声明（planForgeRecords）与官方上限快照；
//   * 官方技能索引（officialIndex / officialChar）与官方 kit 绑定（bindOfficial）；
//   * 紧凑技能 / 特性 / 天赋的清洗（numericBb / cleanSkill / compileSkillList / cleanTrait / cleanTalents）；
//   * `mapOperator`：units.json 里的新干员（形态阶、官方派生、技能、kit、来源、素材 id）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class ForgeImport
    {
        sealed partial class Planner
        {
            sealed class BindResult
            {
                public string @ref;
                public string charId;
                public string zh;
                public string en;
            }

            sealed class OfficialCharInfo
            {
                public List<Dictionary<string, object>> chess = new List<Dictionary<string, object>>();
                public bool op;
            }

            // ---- gameplay 记录（1513–1544）------------------------------------------------------------

            void DeclareGameplay()
            {
                if (Get(pack, "overrides") is List<object> overrides)
                {
                    foreach (var e in overrides)
                    {
                        if (!(e is string es) || !es.Contains(':'))
                        {
                            Skip("overrides:" + SliceChars(JsStr(e), 40), "覆盖声明要写成「文件:id」，这一条没有导入。",
                                "An override must be \"file:id\", so this one was not imported.");
                            continue;
                        }
                        overrideKeys.Add(es);
                    }
                }
                else if (Get(pack, "overrides") != null)
                    Skip("overrides", "overrides 不是列表，没有导入。", "overrides is not a list, so it was not imported.");

                var declaredContent = Get(pack, "content") is List<object> cl
                    ? cl.Where(n => n is string).Cast<string>().ToList() : new List<string>();
                foreach (var name in declaredContent)
                    if (!CONTENT_NAMES.Contains(name))
                        Skip("content:" + name, "这不是 Forge 的数据文件名，也不能当成模式导入。", "This is not a Forge data-file name, and it was not imported as a mode.");

                var bounds = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var t in OfficialBounds.BOUND_TABLES) bounds[t] = Table(t);
                OfficialBounds.Install(OfficialBounds.Remember(bounds));

                var ctx = new ForgePlanCtx
                {
                    SkipFn = (p, zh, en, code, kind, extra) => Skip(p, zh, en, code, kind, extra),
                    AssumeFn = (w, zh, en) => Assume(w, zh, en),
                };
                var gameplay = PlanForgeRecords(
                    name => AsMap(LoadTableFile(files, used, name), name == "tokens" ? "tokenId" : "id"),
                    Table,
                    (prefix, id) => Namespaced(prefix, recordNs, id, seenIds),
                    ctx);
                gameplayRecords.AddRange(gameplay.records);
                recordIds = gameplay.ids;
                foreach (var h in gameplay.handled) gameplayHandled.Add(h);
                foreach (var kv in gameplay.additions)
                {
                    var merged = new Dictionary<string, object>(Table(kv.Key) ?? new Dictionary<string, object>(StringComparer.Ordinal), StringComparer.Ordinal);
                    foreach (var rec in kv.Value) merged[rec.Key] = rec.Value;
                    dataCache[kv.Key] = merged;
                }
                foreach (var kv in recordIds)
                {
                    importedData.Add(kv.Key + " → " + kv.Value);
                    rewrittenData.Add(kv.Key + " → " + kv.Value);
                }
            }

            // ---- 官方索引（1690–1774）-----------------------------------------------------------------

            Dictionary<string, object> OfficialUnits()
                => Table("units") ?? new Dictionary<string, object>(StringComparer.Ordinal);

            (Dictionary<string, HashSet<string>> skills, Dictionary<string, OfficialCharInfo> chars) OfficialIndex()
            {
                if (officialSkills != null)
                    return ((Dictionary<string, HashSet<string>>)officialSkills["skills"], (Dictionary<string, OfficialCharInfo>)officialSkills["chars"]);
                var skills = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
                var chars = new Dictionary<string, OfficialCharInfo>(StringComparer.Ordinal);
                void Note(string skillId, string charId)
                {
                    if (!skills.TryGetValue(skillId, out var set)) skills[skillId] = set = new HashSet<string>(StringComparer.Ordinal);
                    set.Add(charId);
                }
                OfficialCharInfo Entry(string charId)
                {
                    if (!chars.TryGetValue(charId, out var info))
                        chars[charId] = info = new OfficialCharInfo { op = Kits.Registry.ContainsKey(charId) };
                    return info;
                }
                var chess = Table("chess") ?? new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var rRaw in chess.Values)
                {
                    if (!IsObj(rRaw)) continue;
                    var r = (Dictionary<string, object>)rRaw;
                    if (Truthy(Get(r, "isDiy")) || Truthy(Get(r, "isGolden")) || !(Get(r, "charId") is string charId) || charId.Length == 0) continue;
                    object goldenRaw = Get(chess, Get(r, "goldenId") is string gid ? gid : null);
                    var golden = IsObj(goldenRaw) ? (Dictionary<string, object>)goldenRaw : null;
                    object keyVal = Get(r, "baseId") is string ? Get(r, "baseId") : Get(r, "chessId");
                    string key = keyVal as string;
                    var ids = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var s in Get(r, "skills") as List<object> ?? new List<object>())
                        if (Get(s, "skillId") is string sid && sid.Length > 0) ids.Add(sid);
                    if (golden != null)
                        foreach (var s in Get(golden, "skills") as List<object> ?? new List<object>())
                            if (Get(s, "skillId") is string sid && sid.Length > 0) ids.Add(sid);
                    var info = Entry(charId);
                    if (key != null && Kits.Registry.ContainsKey(key))
                        info.chess.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["key"] = key,
                            ["tier"] = Get(r, "tier"),
                            ["def"] = Get(Get(r, "skill"), "skillId"),
                            ["skills"] = ids,
                        });
                    foreach (var id in ids) Note(id, charId);
                }
                foreach (var kv in OfficialUnits())
                {
                    if (!IsObj(kv.Value) || !IsObj(Get(kv.Value, "forms"))) continue;
                    Entry(kv.Key);
                    foreach (var f in ((Dictionary<string, object>)Get(kv.Value, "forms")).Values)
                        foreach (var s in Get(f, "skills") as List<object> ?? new List<object>())
                            if (Get(s, "skillId") is string sid && sid.Length > 0) Note(sid, kv.Key);
                }
                officialSkills = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["skills"] = skills,
                    ["chars"] = chars,
                };
                return (skills, chars);
            }

            bool OfficialChar(object id)
            {
                if (id is string s && s.Length > 0 && derivedChars.Contains(s)) return true;
                if (!(id is string sid) || sid.Length == 0) return false;
                var (_, chars) = OfficialIndex();
                if (chars.ContainsKey(sid)) return true;
                return IsObj(Get(manifestArt, "chars")) && ((Dictionary<string, object>)Get(manifestArt, "chars")).ContainsKey(sid);
            }

            /// <summary>`bindOfficial(skillList, defaultId, as, tier)`：技能 id 全是同一名官方的技能时返回它的 kit。</summary>
            BindResult BindOfficial(IEnumerable<object> skillList, string defaultId, string @as, object tier)
            {
                var ids = skillList.Where(x => x is string && ((string)x).Length > 0).Select(x => (string)x)
                    .Distinct().ToList();
                if (ids.Count == 0) return null;
                var (skills, chars) = OfficialIndex();
                var unmatched = ids.Where(id => !skills.ContainsKey(id)).ToList();
                if (unmatched.Count == ids.Count) return null;
                if (unmatched.Count > 0)
                    return new BindResult
                    {
                        zh = "技能 " + string.Join("、", unmatched.Take(6)) + " 不是官方技能 id。只对上一部分，保留通用 kit。",
                        en = "The skills " + string.Join(", ", unmatched.Take(6)) + " are not official skill ids. A partial match keeps the generic kit.",
                    };
                HashSet<string> owners = null;
                foreach (var id in ids)
                {
                    var set = skills[id];
                    owners = owners == null ? new HashSet<string>(set, StringComparer.Ordinal)
                        : new HashSet<string>(owners.Where(c => set.Contains(c)), StringComparer.Ordinal);
                }
                if (owners == null || owners.Count != 1)
                {
                    var list = (owners ?? new HashSet<string>()).Take(4).ToList();
                    return list.Count > 0
                        ? new BindResult
                        {
                            zh = "这些官方技能同属几名干员（" + string.Join("、", list) + "），对不上唯一一名，保留通用 kit。",
                            en = "These official skills belong to several operators (" + string.Join(", ", list) + "), not to one, so the kit stays generic.",
                        }
                        : new BindResult
                        {
                            zh = "这些官方技能分属不同干员，对不上唯一一名，保留通用 kit。",
                            en = "These official skills belong to different operators, not to one, so the kit stays generic.",
                        };
                }
                string charId = owners.First();
                var info = chars.TryGetValue(charId, out var got) ? got : new OfficialCharInfo();
                if (@as == "diy")
                {
                    return info.op
                        ? new BindResult { @ref = charId, charId = charId }
                        : new BindResult
                        {
                            zh = "官方干员 " + charId + " 在本模拟器里没有自选 kit，保留通用 kit。",
                            en = "The official operator " + charId + " has no 自选 kit in this simulator, so the kit stays generic.",
                        };
                }
                var fits = info.chess.Where(c => ids.All(id => ((HashSet<string>)c["skills"]).Contains(id))).ToList();
                var same = fits.Where(c => Equals(c["def"], defaultId)).ToList();
                var byTier = same.Where(c => Equals(c["tier"], tier)).ToList();
                var pick = same.Count > 1 && byTier.Count == 1 ? byTier : same;
                if (pick.Count == 1) return new BindResult { @ref = (string)pick[0]["key"], charId = charId };
                if (info.op) return new BindResult { @ref = charId, charId = charId };
                if (pick.Count > 1)
                    return new BindResult
                    {
                        zh = "官方干员 " + charId + " 有几份棋子 kit（" + string.Join("、", pick.Select(c => c["key"])) + "），对不上唯一一份，保留通用 kit。",
                        en = "The official operator " + charId + " has several chess kits (" + string.Join(", ", pick.Select(c => c["key"])) + "), not one, so the kit stays generic.",
                    };
                if (fits.Count > 0)
                    return new BindResult
                    {
                        zh = "默认技能 " + defaultId + " 和官方棋子 " + fits[0]["key"] + " 的默认技能 " + fits[0]["def"] + " 不同：那份 kit 的默认规格会落在别的技能上，保留通用 kit。",
                        en = "The default skill " + defaultId + " differs from " + fits[0]["def"] + ", the default of the official piece " + fits[0]["key"] + ": that kit's default spec would land on another skill, so the kit stays generic.",
                    };
                return new BindResult
                {
                    zh = "官方干员 " + charId + " 在本模拟器里没有自己的 kit，保留通用 kit。",
                    en = "The official operator " + charId + " has no kit of its own in this simulator, so the kit stays generic.",
                };
            }

            // ---- 技能 / 特性清洗（1775–1930）------------------------------------------------------------

            Dictionary<string, object> NumericBb(object bbRaw, HashSet<string> dropped, string label, bool skill = false)
            {
                if (!IsObj(bbRaw)) return null;
                var outp = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in (Dictionary<string, object>)bbRaw)
                {
                    if (DANGER_KEYS.Contains(kv.Key)) continue;
                    if (kv.Value is double v && !double.IsNaN(v) && !double.IsInfinity(v) && Math.Abs(v) <= Limit("number"))
                    {
                        var bound = OfficialBounds.OfficialBbRange(kv.Key);
                        double max = skill && OfficialBounds.BbMax(kv.Key) == null && !PluginLimits.IsStepKey(kv.Key)
                            ? Limit("number") : (double)bound["max"];
                        double positiveMin = (double)bound["positiveMin"];
                        if (Math.Abs(v) <= max && !(v > 0 && v < positiveMin)) outp[kv.Key] = v;
                        else dropped.Add(label + "bb." + kv.Key + "=" + JsStr(v) + " (admission bound " + JsStr(bound["max"]) + ", minimum " + JsStr(bound["positiveMin"]) + ")");
                    }
                    else dropped.Add(label + "bb." + kv.Key);
                }
                return outp.Count > 0 ? outp : null;
            }

            Dictionary<string, object> StringMap(object mRaw)
            {
                if (!IsObj(mRaw)) return null;
                var outp = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in ((Dictionary<string, object>)mRaw).Take(32))
                    if (!DANGER_KEYS.Contains(kv.Key) && kv.Value is string sv) outp[kv.Key] = SliceChars(sv, 200);
                return outp.Count > 0 ? outp : null;
            }

            static readonly System.Text.RegularExpressions.Regex RULE_RE =
                new System.Text.RegularExpressions.Regex("^[A-Za-z][A-Za-z0-9_]{0,39}$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

            Dictionary<string, object> CleanTrigger(object tRaw)
            {
                if (!IsObj(tRaw) || !(Get(tRaw, "rule") is string rule) || !RULE_RE.IsMatch(rule)) return null;
                var outp = KitShared.M(
                    "rule", rule,
                    "rawRule", Get(tRaw, "rawRule") is string rr && RULE_RE.IsMatch(rr) ? rr : rule,
                    "customRangeGrid", GridOf(Get(tRaw, "customRangeGrid")));
                if (Equals(Get(tRaw, "allies"), true)) outp["allies"] = true;
                return outp;
            }

            Dictionary<string, object> CleanSkill(Dictionary<string, object> s, string skillId, bool isDefault, HashSet<string> dropped)
            {
                var skill = KitShared.M("skillId", skillId, "name", Get(s, "name") is string nm ? SliceChars(nm, 40) : "技能", "default", isDefault);
                foreach (var kv in s)
                {
                    string k = kv.Key;
                    object v = kv.Value;
                    if (!SKILL_KEEP.Contains(k))
                    {
                        if (v != null && k != "index" && k != "level"
                            && !(k == "iconId" && Equals(v, s.ContainsKey("skillId") ? s["skillId"] : s.ContainsKey("id") ? s["id"] : null)))
                            dropped.Add(k);
                        continue;
                    }
                    if (k == "duration" || k == "spCost" || k == "initSp" || k == "maxChargeTime" || k == "increment")
                    {
                        if (v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Abs(d) <= Limit("number")) skill[k] = v;
                        else if (v != null) dropped.Add(k);
                    }
                    else if (k == "desc" && v is string ds) skill["desc"] = SliceChars(ds, 200);
                    else if (k == "descRaw" && v is string drs) skill["descRaw"] = SliceChars(drs, 400);
                    else if (k == "skillType" || k == "spType" || k == "durationType")
                    {
                        var allowed = k == "skillType" ? SKILL_TYPES : k == "spType" ? SP_TYPES : DURATION_TYPES;
                        if (v is string vs && allowed.Contains(vs)) skill[k] = v;
                        else if (v != null) dropped.Add(k);
                    }
                    else if (k == "bb")
                    {
                        var bb = NumericBb(v, dropped, "", true);
                        if (bb != null) skill["bb"] = bb;
                    }
                    else if (k == "bbStr")
                    {
                        var m = StringMap(v);
                        if (m != null) skill["bbStr"] = m;
                    }
                    else if (k == "trigger")
                    {
                        var t = CleanTrigger(v);
                        if (t != null) skill["trigger"] = t;
                        else if (v != null) dropped.Add(k);
                    }
                    else if (k == "rangeGrid")
                    {
                        var g = GridOf(v);
                        if (g != null) skill["rangeGrid"] = g;
                        else if (v != null) dropped.Add(k);
                    }
                }
                return skill;
            }

            List<object> CompileSkillList(List<object> list, string owner, string tag, string label,
                bool keepIds, string defaultId, HashSet<string> dropped)
            {
                if (list.Count == 0) return null;
                int defaultAt = list.FindIndex(s => Equals(Get(s, "default"), true) || Equals(Get(s, "isDefault"), true));
                if (defaultAt < 0 && !string.IsNullOrEmpty(defaultId))
                    defaultAt = list.FindIndex(s => Equals(s is Dictionary<string, object> sd && sd.ContainsKey("skillId") ? sd["skillId"] : Get(s, "id"), defaultId));
                if (defaultAt < 0)
                {
                    defaultAt = 0;
                    Assume("skill-default", "「" + label + "」没有标默认技能，把第一条当成默认。", "\"" + label + "\" marks no default skill, so the first one was used.");
                }
                var outp = new List<object>();
                for (int i = 0; i < list.Count; i++)
                {
                    var s = list[i] as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
                    string explicitId = s.ContainsKey("skillId") && s["skillId"] is string a && a.Length > 0 ? a
                        : s.ContainsKey("id") && s["id"] is string b && b.Length > 0 ? b : "";
                    string skillId = keepIds && explicitId.Length > 0 ? explicitId : "";
                    if (skillId.Length == 0)
                    {
                        string old = explicitId.Length > 0 ? explicitId
                            : tag != null && tag.Length > 0 ? owner + "_" + tag + "_" + (i + 1) : owner + "_" + (i + 1);
                        if (!skillIds.TryGetValue(old, out skillId) || skillId.Length == 0)
                        {
                            skillId = Namespaced("skx", recordNs, old, seenIds);
                            skillIds[old] = skillId;
                        }
                    }
                    outp.Add(CleanSkill(s, skillId, i == defaultAt, dropped));
                }
                return outp;
            }

            string DefaultOf(List<object> list, string fallback = null)
            {
                object s = list.FirstOrDefault(x => Equals(Get(x, "default"), true) || Equals(Get(x, "isDefault"), true))
                    ?? (fallback != null ? list.FirstOrDefault(x => Equals(x is Dictionary<string, object> d && d.ContainsKey("skillId") ? d["skillId"] : Get(x, "id"), fallback)) : null)
                    ?? list.FirstOrDefault();
                if (s == null) return null;
                if (s is Dictionary<string, object> sd && sd.ContainsKey("skillId")) return sd["skillId"] as string;
                return Get(s, "id") as string;
            }

            Dictionary<string, object> CleanTrait(object t, HashSet<string> dropped)
            {
                if (t is string ts) return ts.Trim().Length > 0 ? KitShared.M("desc", SliceChars(ts, 200)) : null;
                if (!IsObj(t)) return null;
                var outp = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in (Dictionary<string, object>)t)
                {
                    string k = kv.Key;
                    object v = kv.Value;
                    if (k == "desc" && v is string ds) outp["desc"] = SliceChars(ds, 200);
                    else if (k == "descRaw" && v is string drs) outp["descRaw"] = SliceChars(drs, 400);
                    else if (k == "bb") { var bb = NumericBb(v, dropped, "trait."); if (bb != null) outp["bb"] = bb; }
                    else if (k == "bbStr") { var m = StringMap(v); if (m != null) outp["bbStr"] = m; }
                    else if (k == "rangeGrid") { var g = GridOf(v); if (g != null) outp["rangeGrid"] = g; else if (v != null) dropped.Add("trait.rangeGrid"); }
                    else if (v != null && !Equals(v, "")) dropped.Add("trait." + k);
                }
                return outp.Count > 0 ? outp : null;
            }

            List<object> CleanTalents(object listRaw, HashSet<string> dropped)
            {
                if (!(listRaw is List<object> list)) return null;
                var outp = new List<object>();
                foreach (var tRaw in list)
                {
                    if (!IsObj(tRaw)) continue;
                    var t = (Dictionary<string, object>)tRaw;
                    if (Equals(Get(t, "fromModule"), true) || IsInteger(Get(t, "index")) && (double)Get(t, "index") < 0)
                    {
                        dropped.Add("talents(module)");
                        continue;
                    }
                    var one = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var kv in t)
                    {
                        string k = kv.Key;
                        object v = kv.Value;
                        if (k == "name" && v is string nm) one["name"] = SliceChars(nm, 40);
                        else if (k == "desc" && v is string ds) one["desc"] = SliceChars(ds, 200);
                        else if (k == "descRaw" && v is string drs) one["descRaw"] = SliceChars(drs, 400);
                        else if (k == "bb") { var bb = NumericBb(v, dropped, "talents."); if (bb != null) one["bb"] = bb; }
                        else if (k == "bbStr") { var m = StringMap(v); if (m != null) one["bbStr"] = m; }
                        else if (k == "rangeGrid") { var g = GridOf(v); if (g != null) one["rangeGrid"] = g; else if (v != null) dropped.Add("talents.rangeGrid"); }
                        else if (k == "hidden" && v is bool hb) one["hidden"] = hb;
                        else if (k == "index" || k == "fromModule") continue;
                        else if (v != null && !Equals(v, "")) dropped.Add("talents." + k);
                    }
                    outp.Add(one);
                }
                return outp;
            }

            static void RecordExtras(Dictionary<string, object> rec, object form, Dictionary<string, object> op)
            {
                foreach (var k in new[] { "appellation", "subProfessionName" })
                {
                    if (Get(rec, k) is string s && s.Trim().Length > 0) op[k] = SliceChars(s.Trim(), 60);
                }
                if (Get(rec, "nationId") is string nation && System.Text.RegularExpressions.Regex.IsMatch(nation, "^[A-Za-z0-9_-]{1,40}$"))
                    op["nationId"] = nation;
                foreach (var k in new[] { "dmgType", "attackKind", "projectile", "targetPriority" })
                {
                    object v = Get(rec, k) ?? Get(form, k);
                    if (v is string vs && RECORD_ENUMS[k].Contains(vs)) op[k] = vs;
                }
                object fly = Get(rec, "canHitFly") ?? Get(form, "canHitFly");
                if (fly is bool fb) op["canHitFly"] = fb;
            }

            static bool Emptyish(object v)
            {
                if (v == null || Equals(v, false) || Equals(v, "")) return true;
                if (v is List<object> l) return l.Count == 0;
                if (IsObj(v)) return ((Dictionary<string, object>)v).Values.All(Emptyish);
                return false;
            }

            string ProfessionOf(object raw)
            {
                string profession = raw is string s ? s.Trim().ToUpperInvariant() : "";
                if (PROFESSION_ALIAS.TryGetValue(profession, out var alias))
                {
                    Assume("prof-" + profession, "职业 " + profession + " 写成 " + alias + "。", "Profession " + profession + " was written as " + alias + ".");
                    profession = alias;
                }
                return profession;
            }

            string PositionOf(object raw, string profession)
            {
                if (Equals(raw, "MELEE") || Equals(raw, "RANGED")) return (string)raw;
                string position = MELEE.Contains(profession) ? "MELEE" : "RANGED";
                Assume("position", "没有 position，按职业写成 " + position + "。", "No position was set, so it was written as " + position + " from the profession.");
                return position;
            }

            void KitLine(string label, string name, string kitPath, BindResult reason)
            {
                string zh = !string.IsNullOrEmpty(kitPath) ? kitPath : "没有 kit 文件";
                string en = !string.IsNullOrEmpty(kitPath) ? kitPath : "no kit file";
                Assume("generic-" + label, "[ASSUMED] " + label + ": 未导入 kit 时使用通用技能。",
                    "[ASSUMED] " + label + ": skills without an imported kit use generic behavior; complex talents are not inferred.");
                if (reason != null)
                    Skip(label + "#kit", reason.zh + "「" + name + "」在数据插件里用通用 kit（" + zh + "）。",
                        reason.en + " \"" + name + "\" uses the generic kit in the content plugin (" + en + ").");
                else
                    Skip(label + "#kit",
                        "技能逻辑映射不成 kitRef、JSON SkillSpec 或 DSL，「" + name + "」在数据插件里用通用 kit（" + zh + "）。脚本不在导入时运行。",
                        "The skill logic does not map to a kitRef, a JSON SkillSpec or DSL, so \"" + name + "\" uses the generic kit in the content plugin (" + en + "). No script runs during the import.",
                        "PLUGIN_FORGE_SCRIPT");
            }

            // ---- mapOperator（1942–2071）--------------------------------------------------------------

            string MapOperator(string rawId, object recRaw)
            {
                if (!IsObj(recRaw))
                {
                    Skip("units:" + rawId, "干员记录不是对象，没有导入。", "The operator record is not an object, so it was not imported.", null, "operators");
                    return null;
                }
                var rec = (Dictionary<string, object>)recRaw;
                string recCharId = rec.ContainsKey("charId") && rec["charId"] is string rc ? rc : rawId;
                if (System.Text.RegularExpressions.Regex.IsMatch(recCharId, "^char_[0-9]+_") && !InstalledChar(recCharId))
                {
                    try
                    {
                        var u = DeriveChar(recCharId, Get(rec, "tier") ?? Get(rec, "rarity") ?? 6.0);
                        var merged = new Dictionary<string, object>(u, StringComparer.Ordinal);
                        foreach (var kv in rec) merged[kv.Key] = kv.Value;
                        var forms = new Dictionary<string, object>(Get(u, "forms") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal), StringComparer.Ordinal);
                        foreach (var kv in Get(rec, "forms") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal))
                            forms[kv.Key] = kv.Value;
                        merged["forms"] = forms;
                        rec = merged;
                    }
                    catch (Exception e)
                    {
                        Skip("units:" + rawId + "#official", e.Message, e.Message, null, "operators");
                        return null;
                    }
                }
                string name = Get(rec, "name") is string n ? SliceChars(n.Trim(), 60) : "";
                string profession = ProfessionOf(Get(rec, "profession"));
                string subProfessionId = Get(rec, "subProfessionId") is string subId ? subId : null;
                if (name.Length == 0 || !PROFESSIONS.Contains(profession) || subProfessionId == null || subProfessionId.Trim().Length == 0)
                {
                    Skip("units:" + rawId, "干员缺名字、职业或分支，没有导入。", "The operator lacks a name, profession or branch, so it was not imported.", null, "operators");
                    return null;
                }
                object rarityRaw = Get(rec, "rarity");
                if (!IsInteger(rarityRaw) || (double)rarityRaw < 1 || (double)rarityRaw > 6)
                {
                    Skip("units:" + rawId, "星级不在 1–6，没有导入。", "Rarity is not from 1 to 6, so it was not imported.", null, "operators");
                    return null;
                }
                double rarity = (double)rarityRaw;
                var formsIn = Get(rec, "forms") as Dictionary<string, object>;
                if (formsIn == null)
                {
                    Skip("units:" + rawId, "没有形态（forms），没有导入。", "There are no forms, so it was not imported.", null, "operators");
                    return null;
                }
                var keys = FormOrder(formsIn.Keys);
                var picked = keys.Select(k => formsIn[k]).Where(f => IsObj(f) && FiniteStats(Get(f, "stats") ?? f, null) != null).ToList();
                if (picked.Count == 0)
                {
                    Skip("units:" + rawId, "形态里没有能用的数值，没有导入。", "No form has usable stats, so it was not imported.", null, "operators");
                    return null;
                }
                Assume("forms", "Forge 的形态阶（phase/level/skillLevel/equipLevel，或一个整数）按数字比较：最低一阶是 normal，最高一阶是 elite。",
                    "Forge form ranks (phase/level/skillLevel/equipLevel, or one integer) are compared as numbers: the lowest is normal, the highest is elite.");
                string position = PositionOf(Get(rec, "position"), profession);
                var pool = Get(pack, "operators") is Dictionary<string, object> po ? po : new Dictionary<string, object>(StringComparer.Ordinal);
                bool declared = pool.ContainsKey(rawId) || rec.ContainsKey("charId") && rec["charId"] is string rcid && pool.ContainsKey(rcid);
                object poolRecRaw = (pool.ContainsKey(rawId) ? pool[rawId] : null)
                    ?? (rec.ContainsKey("charId") && rec["charId"] is string rcid2 && pool.ContainsKey(rcid2) ? pool[rcid2] : null)
                    ?? new Dictionary<string, object>(StringComparer.Ordinal);
                var poolRec = IsObj(poolRecRaw) ? (Dictionary<string, object>)poolRecRaw : new Dictionary<string, object>(StringComparer.Ordinal);
                string @as = "chess";
                if (declared && rarity == 6)
                {
                    @as = "diy";
                    Assume("diy-only", "「" + name + "」只在 operators 里声明为六星，写成自选（diy），不放进商店。",
                        "\"" + name + "\" is a 6★ declared only in operators, so it was written as a recruit-pool operator (diy), not as a shop piece.");
                }
                else if (declared && rarity != 6)
                {
                    @as = "chess";
                    Assume("diy-rarity", "「" + name + "」进了自选声明但不是六星。自选池只要六星，所以写成棋子（chess）。",
                        "\"" + name + "\" is declared for the recruit pool but is not 6★. The pool is 6★ only, so it was written as chess.");
                }
                if (@as == "chess" && chessCovered.TryGetValue(rawId, out var coveredBy))
                {
                    Skip("units:" + rawId, "它的棋子来自 chess.json 的 " + coveredBy + "，没有再写一份棋子。",
                        "Its shop piece is the chess.json pair " + coveredBy + ", so it was not written a second time.");
                    return null;
                }
                var bonds = new List<string>();
                var seenBond = new HashSet<string>(StringComparer.Ordinal);
                foreach (var b in (Get(poolRec, "bonds") as List<object> ?? new List<object>())
                    .Concat(Get(rec, "bonds") as List<object> ?? new List<object>()))
                    if (b is string bs && seenBond.Add(bs)) bonds.Add(bs);
                var bondTable = Table("bonds");
                var knownBonds = bonds.Where(b => bondTable != null && bondTable.ContainsKey(b)).ToList();
                if (bonds.Count > 0 && knownBonds.Count != bonds.Count)
                    Skip("units:" + rawId + "#bonds", "有的盟约在本安装里不存在，那些盟约没有写上。", "Some bonds do not exist in this installation, so those bonds were not written.");
                if (knownBonds.Count == 0)
                {
                    Skip("units:" + rawId,
                        @as == "diy" ? "自选干员也要至少一个本安装里存在的盟约，没有导入这个干员。" : "棋子需要至少一个本安装里存在的盟约，没有导入这个干员。",
                        @as == "diy" ? "A recruit-pool operator still needs a bond that exists in this installation, so this operator was not imported." : "A chess operator needs a bond that exists in this installation, so this operator was not imported.",
                        null, "operators");
                    return null;
                }
                string charId = Namespaced("char_x", recordNs, rawId, seenIds);
                charIds[rawId] = charId;
                if (rec.ContainsKey("charId") && rec["charId"] is string rchar && rchar != rawId) charIds[rchar] = charId;
                var target = KitShared.M("charId", charId, "label", name);
                recordTargets[rawId] = target;
                if (rec.ContainsKey("charId") && rec["charId"] is string rchar2 && rchar2.Length > 0) recordTargets[rchar2] = target;

                var formSkills = picked.Select(f => (Get(f, "skills") as List<object> ?? new List<object>()).Where(IsObj).ToList()).ToList();
                var topSkills = (Get(rec, "skills") as List<object> ?? new List<object>()).Where(IsObj).ToList();
                object spec = IsObj(Get(rec, "skillSpec")) ? Get(rec, "skillSpec")
                    : IsObj(Get(Get(rec, "kit"), "spec")) ? Get(Get(rec, "kit"), "spec")
                    : IsObj(Get(rec, "spec")) ? Get(rec, "spec") : null;
                bool specOk = spec != null && PluginSkillSpec.ValidateSkillSpec(spec).Count == 0;
                var baseList = topSkills.Count > 0 ? topSkills : formSkills.FirstOrDefault(l => l.Count > 0) ?? new List<object>();
                var binding = specOk ? null : BindOfficial(
                    formSkills.SelectMany(l => l).Select(s => s is Dictionary<string, object> sd && sd.ContainsKey("skillId") ? sd["skillId"] : Get(s, "id"))
                        .Concat(topSkills.Select(s => s is Dictionary<string, object> sd && sd.ContainsKey("skillId") ? sd["skillId"] : Get(s, "id"))),
                    DefaultOf(baseList), @as, rarity);
                bool keepIds = binding != null && binding.@ref != null;
                var droppedFields = new HashSet<string>(StringComparer.Ordinal);
                var compiledForms = new List<List<object>>();
                for (int idx = 0; idx < formSkills.Count; idx++)
                    compiledForms.Add(CompileSkillList(formSkills[idx], rawId, "f" + idx, name, keepIds, null, droppedFields));
                var compiledTop = CompileSkillList(topSkills, rawId, "", name, keepIds, null, droppedFields);
                var fallback = compiledForms.FirstOrDefault(x => x != null) ?? compiledTop;
                if (fallback == null)
                {
                    Skip("units:" + rawId, "没有技能，不能做成干员，没有导入。", "There is no skill, so this cannot become an operator and was not imported.", null, "operators");
                    return null;
                }
                var fieldsDropped = new HashSet<string>(StringComparer.Ordinal);
                Dictionary<string, object> OneForm(object fRaw, int idx)
                {
                    var f = fRaw as Dictionary<string, object>;
                    var stats = FiniteStats(Get(f, "stats") ?? f, null);
                    var grid = GridOf(Get(f, "rangeGrid") ?? Get(rec, "rangeGrid"));
                    if (grid == null)
                        Assume("range", "缺攻击范围，写成 [[0, 0]]。请作者改成真实范围。", "No attack range was found, so it was written as [[0, 0]]. The author should replace it.");
                    var outp = KitShared.M(
                        "stats", stats,
                        "rangeGrid", grid ?? new List<object> { new List<object> { 0.0, 0.0 } },
                        "skills", compiledForms[idx] ?? compiledTop ?? fallback);
                    if (Get(rec, "tags") is List<object> tags) outp["tags"] = tags;
                    if (Get(f, "tokens") is List<object> tokList)
                    {
                        var tokens = tokList.Where(id => Table("tokens") != null && Table("tokens").ContainsKey(JsStr(id))).ToList();
                        outp["tokens"] = tokens;
                        foreach (var id in tokList) if (!tokens.Contains(id)) fieldsDropped.Add("tokens." + JsStr(id));
                    }
                    var trait = IsObj(Get(f, "trait")) ? CleanTrait(Get(f, "trait"), fieldsDropped) : null;
                    if (trait != null) outp["trait"] = trait;
                    var talents = CleanTalents(Get(f, "talents"), fieldsDropped);
                    if (talents != null && talents.Count > 0) outp["talents"] = talents;
                    return outp;
                }
                var skills = compiledTop ?? fallback;
                object kit = "generic";
                if (specOk) kit = KitShared.M("spec", spec);
                else if (spec != null)
                    Skip("units:" + rawId + "#spec", "JSON 技能规格没通过校验，改成通用 kit。", "The JSON skill spec did not validate, so the kit is generic.");
                string kitPath = Get(rec, "kit") is string kp ? kp
                    : Get(Get(rec, "kit"), "script") is string ks ? ks
                    : Get(rec, "kitFile") is string kf ? kf : null;
                if (kitPath != null)
                {
                    string found = Lookup(files, kitPath);
                    if (found != null) used.Add(found);
                    if (found != null && Manifests.ExtOf(found) == ".js") explicitKits[found] = target;
                }
                if (binding != null && binding.@ref != null)
                {
                    kit = KitShared.M("ref", binding.@ref);
                    importedData.Add("units:" + rawId + " kit → " + binding.@ref + "（官方 " + binding.charId + " · official）");
                    rewrittenData.Add(rawId + " kit → ref " + binding.@ref);
                }
                else if (Equals(kit, "generic"))
                {
                    string namedKit = new[] { rawId, rec.ContainsKey("charId") ? rec["charId"] as string : null }
                        .Where(k => k != null).Select(k => "kits/" + k + ".js").FirstOrDefault(f => files.Has(f));
                    genericKits.Add(KitShared.M(
                        "label", "units:" + rawId, "name", name,
                        "kitPath", kitPath ?? namedKit, "reason", binding, "charId", charId));
                    rewrittenData.Add(rawId + " kit → generic");
                }
                var normalForm = OneForm(picked[0], 0);
                var op = KitShared.M(
                    "op", 1.0, "charId", charId, "name", name, "profession", profession,
                    "subProfessionId", SliceChars(subProfessionId.Trim(), 40), "position", position, "rarity", rarity, "as", @as,
                    "forms", KitShared.M("normal", normalForm, "elite", OneForm(picked[picked.Count - 1], picked.Count - 1)),
                    "skills", skills, "kit", kit);
                if (knownBonds.Count > 0)
                    op["chess"] = KitShared.M("tier", rarity, "bonds", knownBonds.Cast<object>().ToList());
                if (Get(rec, "trait") is string traitText) op["trait"] = KitShared.M("desc", SliceChars(traitText, 120));
                else if (IsObj(Get(rec, "trait")) && Get(Get(rec, "trait"), "desc") is string traitDesc)
                    op["trait"] = KitShared.M("desc", SliceChars(traitDesc, 120));
                RecordExtras(rec, picked[0], op);
                object source = Get(rec, "base") is string baseIdText ? Get(Table("chess"), baseIdText) : null;
                if (IsObj(source))
                {
                    var origin = KitShared.M("chessId", Get(rec, "base"));
                    if (Truthy(Get(source, "charId"))) origin["charId"] = Get(source, "charId");
                    op["origin"] = origin;
                }
                else if (InstalledChar(Get(rec, "base"))) op["origin"] = KitShared.M("charId", Get(rec, "base"));
                else if (InstalledChar(Get(rec, "charId"))) op["origin"] = KitShared.M("charId", Get(rec, "charId"));
                else if (Get(rec, "base") != null)
                    Skip("units:" + rawId + "#base", "官方来源不存在，没有保留来源引用。", "The official source does not exist; its provenance reference was omitted.");
                if (droppedFields.Count > 0)
                    Skip("units:" + rawId + "#skill-fields",
                        "技能字段 " + string.Join("、", droppedFields.Take(8)) + " 写不进紧凑记录，没有照抄。",
                        "Skill fields " + string.Join(", ", droppedFields.Take(8)) + " do not fit the compact record, so they were not copied.");
                if (fieldsDropped.Count > 0)
                    Skip("units:" + rawId + "#fields",
                        "字段 " + string.Join("、", fieldsDropped.Take(8)) + " 写不进紧凑记录，没有照抄。",
                        "Fields " + string.Join(", ", fieldsDropped.Take(8)) + " do not fit the compact record, so they were not copied.");
                string artRef = Get(rec, "artRef") is string ar ? ar : Get(rec, "art") is string artStr ? artStr : null;
                if (artRef != null) op["art"] = KitShared.M("ref", artRef);
                if (IsObj(Get(rec, "assets")))
                {
                    var exact = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var kv in (Dictionary<string, object>)Get(rec, "assets"))
                        if (System.Text.RegularExpressions.Regex.IsMatch(kv.Key, "^(avatar|portrait|spine|voice|skillIcon|subProfIcon)(Golden)?$")
                            && kv.Value is string av && av.Length > 0) exact[kv.Key] = av;
                    if (exact.Count > 0)
                    {
                        var art = new Dictionary<string, object>(
                            Get(op, "art") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal), StringComparer.Ordinal);
                        art["assets"] = exact;
                        op["art"] = art;
                    }
                }
                var powers = Get(poolRec, "powers") as List<object>;
                if (powers != null && powers.All(p => p is string) && @as != "chess")
                    op["powers"] = powers.Take(8).ToList();
                operators.Add(op);
                importedData.Add("units:" + rawId + " → " + charId);
                rewrittenData.Add(rawId + " → " + charId);
                return charId;
            }
        }
    }
}
