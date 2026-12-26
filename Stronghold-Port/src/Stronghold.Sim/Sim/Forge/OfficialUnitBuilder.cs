// Stronghold.Sim / Forge/OfficialUnitBuilder.cs
//
// 逐行移植自原工程 server/plugins/officialUnitBuilder.js（第 672 批）：
//   * 文本 / 黑板助手（unescapeNewlines / stripRich / cleanNum / flattenBB / formatValue / resolvePlaceholders）；
//   * 练度与潜能（interpolateAttrs / withPotential / statsFrom / bestCandidate / unlocked）；
//   * 技能（buildSkill / resolveTrigger / activeAttackGrid / strictlyContains）与模组部件；
//   * 特性 / 天赋（traitRecord / applyModuleTraitParts / baseTalentList / moduleTalentChanges / mergeTalentChanges）；
//   * 棋子同源的 unit 形态（buildUnitForm / buildUnitHead / classifyAttack）与 `deriveOfficialUnit`。
// 仅 forge 导入用：数据全部来自本地 .cache/gamedata，读包内的字节从不进入这些表。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class OfficialUnitBuilder
    {
        // ---- 取值助手（与 JS 的类型判断对齐）--------------------------------------------------------

        static object Get(object o, string k) => o is Dictionary<string, object> d && d.TryGetValue(k, out var v) ? v : null;
        static List<object> Arr(object v) => v as List<object>;
        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;
        static bool IsObj(object v) => v is Dictionary<string, object>;
        static bool Truthy(object v) => Json.Truthy(v);
        static string Str(object v) => v as string;
        static double Num(object v) => Json.Num(v, 0);

        static double NumOrNaN(object v)
        {
            if (v is double d) return d;
            if (v == null) return double.NaN;
            return Json.Num(v, double.NaN);
        }

        static Dictionary<string, object> Dict() => new Dictionary<string, object>(StringComparer.Ordinal);

        static void Warn(string message) { /* 原版默认 warn 是空函数 */ }

        static string JsStr(object v)
            => v is string s ? s : v is double d ? GameLogicShared.JsNum(d) : v == null ? "" : Convert.ToString(v, CultureInfo.InvariantCulture) ?? "";

        // ---- 文本与黑板 ----------------------------------------------------------------------------

        static readonly Regex RICH_AT = new Regex("<[@$#][^<>]*>", RegexOptions.CultureInvariant);
        static readonly Regex RICH_CLOSE = new Regex("</>", RegexOptions.CultureInvariant);
        static readonly Regex RICH_COLOR = new Regex("</?color[^<>]*>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex RICH_BI = new Regex("</?[bi]>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex PLACEHOLDER = new Regex("\\{(-?)([^{}:]+)(?::([^{}]+))?\\}", RegexOptions.CultureInvariant);
        static readonly Regex PASSIVE_RANGE_EXPAND = new Regex("被动效果：攻击范围扩大", RegexOptions.CultureInvariant);
        static readonly Regex ATTACK_RANGE_CHANGE = new Regex(
            "攻击(?:范围|距离)(?:与溅射范围)?(?:扩大|增大|改变|改为|缩小|缩短|加长|增加|\\+|(?:向前|往前)?延伸|朝[^，。；]{1,8}扩大)",
            RegexOptions.CultureInvariant);

        static string UnescapeNewlines(string s) => s.Replace("\\n", "\n");

        static object StripRich(object raw)
        {
            if (!(raw is string s)) return raw ?? null;
            string t = UnescapeNewlines(s);
            t = RICH_AT.Replace(t, "");
            t = RICH_CLOSE.Replace(t, "");
            t = RICH_COLOR.Replace(t, "");
            t = RICH_BI.Replace(t, "");
            return t;
        }

        static object RichRaw(object raw) => raw is string s ? UnescapeNewlines(s) : raw ?? null;

        /// <summary>去掉浮点噪声；整数与 ≥1e6 的值原样返回。</summary>
        public static double CleanNum(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return v;
            if (v == Math.Floor(v) || Math.Abs(v) >= 1e6) return v;
            return JsRound(v * 1e6) / 1e6;
        }

        static object CleanNumObj(object v) => v is double d ? CleanNum(d) : v;

        /// <summary>JS 的 Math.round：floor(x + 0.5)（含 -0.5 → 0）。</summary>
        static double JsRound(double v) => double.IsNaN(v) || double.IsInfinity(v) ? v : Math.Floor(v + 0.5);

        static (Dictionary<string, object> bb, Dictionary<string, object> bbStr) FlattenBB(List<object> list, string ctxLabel = "")
        {
            var bb = Dict();
            var bbStr = Dict();
            bool Taken(string x) => bb.ContainsKey(x) || bbStr.ContainsKey(x);
            foreach (var e in list ?? new List<object>())
            {
                if (!(e is Dictionary<string, object> ed) || !(Get(ed, "key") is string key)) continue;
                string k = key;
                if (Taken(k))
                {
                    int i = 1;
                    while (Taken(key + "_" + JsStr((double)i))) i++;
                    k = key + "_" + JsStr((double)i);
                    if (ctxLabel.Length > 0) Warn("duplicate blackboard key " + key + " in " + ctxLabel + " (stored as " + k + ")");
                }
                object rawVal = Get(ed, "value");
                double num;
                if (rawVal is double rd) num = CleanNum(rd);
                else
                {
                    double n = Json.Num(rawVal, 0);
                    if (double.IsNaN(n) || n == 0) n = 0; // JS `Number(x) || 0`
                    num = CleanNum(n);
                }
                object vs = Get(ed, "valueStr");
                bool hasStr = vs != null && !(vs is string vss && vss.Length == 0);
                if (!hasStr || num != 0) bb[k] = num;
                if (hasStr) bbStr[k] = JsStr(vs);
            }
            return (bb, bbStr);
        }

        /// <summary>`formatValue(v, fmt)`：'0%' / '0.0%' / '0' / '0.0' 这类客户端格式串。</summary>
        static string FormatValue(double v, string fmt)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return GameLogicShared.JsNum(v);
            if (fmt == null) return GameLogicShared.JsNum(CleanNum(v));
            bool pct = fmt.EndsWith("%", StringComparison.Ordinal);
            string core = pct ? fmt.Substring(0, fmt.Length - 1) : fmt;
            int decimals = core.Contains(".") ? core.Split('.')[1].Length : 0;
            double x = pct ? v * 100 : v;
            double scaled = Math.Abs(x) * Math.Pow(10, decimals) + 1e-9;
            double rounded = Math.Sign(x) * JsRound(scaled) / Math.Pow(10, decimals);
            return ToFixed(rounded, decimals) + (pct ? "%" : "");
        }

        static string ToFixed(double v, int decimals)
        {
            if (Math.Abs(v) >= 1e21) return GameLogicShared.JsNum(v);
            var r = Math.Round(v, Math.Min(decimals, 15), MidpointRounding.AwayFromZero);
            if (r == 0) r = 0; // 归掉 -0
            return r.ToString("F" + decimals.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        }

        static string ResolvePlaceholders(object textObj, Dictionary<string, object> bb, Dictionary<string, object> bbStr, string label = null)
        {
            if (!(textObj is string text)) return textObj == null ? null : JsStr(textObj);
            var lower = Dict();
            foreach (var kv in bb ?? new Dictionary<string, object>()) lower[kv.Key.ToLowerInvariant()] = kv.Value;
            var lowerStr = Dict();
            foreach (var kv in bbStr ?? new Dictionary<string, object>()) lowerStr[kv.Key.ToLowerInvariant()] = kv.Value;
            return PLACEHOLDER.Replace(text, m =>
            {
                bool neg = m.Groups[1].Value == "-";
                string key = m.Groups[2].Value;
                bool hasFmt = m.Groups[3].Success;
                string fmt = hasFmt ? m.Groups[3].Value : null;
                string k = key.Trim().ToLowerInvariant();
                if (lowerStr.TryGetValue(k, out var sv) && (!lower.ContainsKey(k) || !hasFmt)) return JsStr(sv);
                if (lower.TryGetValue(k, out var v))
                {
                    double d = v is double dd ? dd : Num(v);
                    return FormatValue(neg ? -d : d, fmt);
                }
                if (!string.IsNullOrEmpty(label)) Warn("unresolved placeholder " + m.Value + " in " + label);
                return m.Value;
            });
        }

        static Dictionary<string, object> TextPair(object raw, Dictionary<string, object> bb, Dictionary<string, object> bbStr, string label = null)
        {
            object resolved = bb != null ? ResolvePlaceholders(RichRaw(raw), bb, bbStr, label) : RichRaw(raw);
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["desc"] = StripRich(resolved),
                ["descRaw"] = resolved,
            };
        }

        /// <summary>`naturalCmp`：数字段按数值比较（chess_char_1_10_a 之类）。</summary>
        static int NaturalCmp(string a, string b)
        {
            a = a ?? ""; b = b ?? "";
            int i = 0, j = 0;
            while (i < a.Length && j < b.Length)
            {
                char chA = a[i], chB = b[j];
                if (chA >= '0' && chA <= '9' && chB >= '0' && chB <= '9')
                {
                    int si = i, sj = j;
                    while (i < a.Length && a[i] >= '0' && a[i] <= '9') i++;
                    while (j < b.Length && b[j] >= '0' && b[j] <= '9') j++;
                    string na = a.Substring(si, i - si).TrimStart('0');
                    string nb = b.Substring(sj, j - sj).TrimStart('0');
                    if (na.Length != nb.Length) return na.Length < nb.Length ? -1 : 1;
                    int c = string.CompareOrdinal(na, nb);
                    if (c != 0) return c < 0 ? -1 : 1;
                    continue;
                }
                if (chA != chB)
                {
                    char loA = char.ToLowerInvariant(chA), loB = char.ToLowerInvariant(chB);
                    if (loA != loB) return loA < loB ? -1 : 1;
                    return chA < chB ? -1 : 1;
                }
                i++; j++;
            }
            return (a.Length - i) - (b.Length - j);
        }

        // ---- 练度 / 潜能 ---------------------------------------------------------------------------

        static readonly Dictionary<string, int> PHASE_INDEX = new Dictionary<string, int>(StringComparer.Ordinal)
        { ["PHASE_0"] = 0, ["PHASE_1"] = 1, ["PHASE_2"] = 2 };

        static int PhaseIdx(object p) => p is double d ? (int)d : p is string s && PHASE_INDEX.TryGetValue(s, out var i) ? i : 0;

        static bool Unlocked(object cond, double phase, double level, int potRank = 0, double reqPot = 0)
        {
            if (reqPot > potRank) return false;
            if (!(cond is Dictionary<string, object> cd)) return true;
            var p = PhaseIdx(Get(cd, "phase"));
            if (p < phase) return true;
            if (p > phase) return false;
            object lv = Get(cd, "level");
            double need = lv is double ld ? ld : 1;
            if (need == 0) need = 1;
            return need <= level;
        }

        static Dictionary<string, object> BestCandidate(List<object> cands, double phase, double level, int potRank = 0)
        {
            Dictionary<string, object> best = null;
            foreach (var c in cands ?? new List<object>())
            {
                if (c is Dictionary<string, object> cd
                    && Unlocked(Get(cd, "unlockCondition"), phase, level, potRank, Num(Get(cd, "requiredPotentialRank"))))
                    best = cd;
            }
            return best;
        }

        static readonly Dictionary<string, string> POTENTIAL_ATTRS = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["MAX_HP"] = "maxHp", ["ATK"] = "atk", ["DEF"] = "def", ["MAGIC_RESISTANCE"] = "magicResistance",
            ["COST"] = "cost", ["RESPAWN_TIME"] = "respawnTime", ["ATTACK_SPEED"] = "attackSpeed",
            ["BLOCK_CNT"] = "blockCnt", ["BASE_ATTACK_TIME"] = "baseAttackTime",
        };

        static Dictionary<string, object> WithPotential(Dictionary<string, object> character, Dictionary<string, object> attrs, int potRank, string label)
        {
            if (attrs == null) return null;
            var outp = new Dictionary<string, object>(attrs, StringComparer.Ordinal);
            foreach (var rank in (Arr(Get(character, "potentialRanks")) ?? new List<object>()).Take(potRank))
            {
                var mods = Arr(Get(Get(Get(rank, "buff"), "attributes"), "attributeModifiers")) ?? new List<object>();
                foreach (var m in mods)
                {
                    if (!(m is Dictionary<string, object> md)) continue;
                    string type = Str(Get(md, "attributeType"));
                    string key = type != null && POTENTIAL_ATTRS.TryGetValue(type, out var mapped) ? mapped : null;
                    if (key == null || !(Str(Get(md, "formulaItem")) == "ADDITION") || !(Get(md, "value") is double val)
                        || Truthy(Get(md, "loadFromBlackboard")) || Truthy(Get(md, "fetchBaseValueFromSourceEntity")))
                    {
                        Warn(label + ": potential modifier " + JsStr(Get(md, "attributeType")) + " " + JsStr(Get(md, "formulaItem")) + " not applied");
                        continue;
                    }
                    double cur = outp.TryGetValue(key, out var cv) && cv is double cvd ? cvd : 0;
                    outp[key] = cur + val;
                }
            }
            return outp;
        }

        /// <summary>range_table 的格子（朝右）→ JSON 的 [[row,col]…]；未知 id 返回 null。</summary>
        static List<object> RangeGrid(Dictionary<string, object> ctx, string rangeId)
        {
            if (string.IsNullOrEmpty(rangeId)) return null;
            var r = Get(Get(ctx, "rangeTable"), rangeId) as Dictionary<string, object>;
            if (r == null) { Warn("unknown rangeId " + rangeId); return null; }
            var outp = new List<object>();
            foreach (var g in Arr(Get(r, "grids")) ?? new List<object>())
            {
                if (g is Dictionary<string, object> gd)
                    outp.Add(new List<object> { Num(Get(gd, "row")), Num(Get(gd, "col")) });
            }
            return outp;
        }

        static List<object> CopyGrid(List<object> grid)
        {
            var outp = new List<object>();
            foreach (var p in grid ?? new List<object>())
                outp.Add(p is List<object> pr ? new List<object>(pr) : p);
            return outp;
        }

        static Dictionary<string, object> InterpolateAttrs(Dictionary<string, object> character, double phase, double level)
        {
            var phases = Arr(Get(character, "phases"));
            int pi = (int)phase;
            if (phases == null || pi < 0 || pi >= phases.Count) return null;
            var ph = phases[pi] as Dictionary<string, object>;
            if (ph == null) return null;
            var kfs = Arr(Get(ph, "attributesKeyFrames")) ?? new List<object>();
            if (kfs.Count == 0) return null;
            object maxLevelRaw = Get(ph, "maxLevel");
            double maxLevel = maxLevelRaw is double ml && ml != 0 ? ml : level;
            double lv = Math.Max(1, Math.Min(level, maxLevel));
            var a = kfs[0] as Dictionary<string, object>;
            var b = kfs[kfs.Count - 1] as Dictionary<string, object>;
            for (int i = 0; i < kfs.Count - 1; i++)
            {
                if (lv >= Num(Get(kfs[i], "level")) && lv <= Num(Get(kfs[i + 1], "level")))
                {
                    a = kfs[i] as Dictionary<string, object>;
                    b = kfs[i + 1] as Dictionary<string, object>;
                    break;
                }
            }
            if (a == null || b == null) return null;
            double al = Num(Get(a, "level")), bl = Num(Get(b, "level"));
            double t = bl == al ? 0 : (lv - al) / (bl - al);
            var ad = Obj(Get(a, "data")) ?? Dict();
            var bd = Obj(Get(b, "data")) ?? Dict();
            var outp = Dict();
            foreach (var kv in ad)
            {
                object v1 = Get(bd, kv.Key);
                outp[kv.Key] = kv.Value is double v0 && v1 is double vvd ? v0 + (vvd - v0) * t : kv.Value;
            }
            return outp;
        }

        static readonly Dictionary<string, string> MODULE_ATTR_MAP = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["max_hp"] = "maxHp", ["atk"] = "atk", ["def"] = "def", ["magic_resistance"] = "res",
            ["attack_speed"] = "aspd", ["cost"] = "cost", ["respawn_time"] = "respawnTime",
            ["block_cnt"] = "blockCnt", ["base_attack_time"] = "bat", ["max_deploy_count"] = "deployLimit",
            ["max_deck_stack_cnt"] = "deckStack",
        };

        static double ToInt32(object v)
        {
            double d = NumOrNaN(v);
            if (double.IsNaN(d) || double.IsInfinity(d)) return 0;
            double t = Math.Truncate(d) % 4294967296.0;
            if (t < 0) t += 4294967296.0;
            return t >= 2147483648.0 ? t - 4294967296.0 : t;
        }

        static Dictionary<string, object> StatsFrom(Dictionary<string, object> attrs, Dictionary<string, double> bonus = null)
        {
            if (attrs == null) return null;
            var s = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["maxHp"] = JsRound(NumOrNaN(Get(attrs, "maxHp"))),
                ["atk"] = JsRound(NumOrNaN(Get(attrs, "atk"))),
                ["def"] = JsRound(NumOrNaN(Get(attrs, "def"))),
                ["res"] = CleanNum(NumOrNaN(Get(attrs, "magicResistance"))),
                ["cost"] = JsRound(NumOrNaN(Get(attrs, "cost"))),
                ["blockCnt"] = JsRound(NumOrNaN(Get(attrs, "blockCnt"))),
                ["bat"] = CleanNum(NumOrNaN(Get(attrs, "baseAttackTime"))),
                ["aspd"] = CleanNum(NumOrNaN(Get(attrs, "attackSpeed"))),
                ["respawnTime"] = JsRound(NumOrNaN(Get(attrs, "respawnTime"))),
                ["spRecovery"] = CleanNum(NumOrNaN(Get(attrs, "spRecoveryPerSec"))),
                ["hpRecoveryPerSec"] = CleanNum(NumOrNaN(Get(attrs, "hpRecoveryPerSec"))),
                ["moveSpeed"] = CleanNum(NumOrNaN(Get(attrs, "moveSpeed"))),
                ["tauntLevel"] = ToInt32(Get(attrs, "tauntLevel")),
                ["massLevel"] = ToInt32(Get(attrs, "massLevel")),
                ["deployLimit"] = ToInt32(Get(attrs, "maxDeployCount")),
                ["deckStack"] = ToInt32(Get(attrs, "maxDeckStackCnt")),
            };
            foreach (var kv in bonus ?? new Dictionary<string, double>())
            {
                if (!MODULE_ATTR_MAP.TryGetValue(kv.Key, out var f)) { Warn("unmapped module attribute key " + kv.Key); continue; }
                double cur = s.TryGetValue(f, out var cv) && cv is double cvd ? cvd : 0;
                s[f] = CleanNum(cur + kv.Value);
            }
            return s;
        }

        static Dictionary<string, object> ImmunitiesOf(Dictionary<string, object> attrs)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["stun"] = Truthy(Get(attrs, "stunImmune")),
                ["silence"] = Truthy(Get(attrs, "silenceImmune")),
                ["sleep"] = Truthy(Get(attrs, "sleepImmune")),
                ["frozen"] = Truthy(Get(attrs, "frozenImmune")),
                ["levitate"] = Truthy(Get(attrs, "levitateImmune")),
            };

        // ---- 技能 / 触发 ---------------------------------------------------------------------------

        static readonly Dictionary<string, string> TRIGGER_RENAME = new Dictionary<string, string>(StringComparer.Ordinal)
        { ["ALWAYS"] = "SP_FULL", ["CUSTOM_RANGE_SEARCH_ENEMY"] = "CUSTOM_RANGE" };

        static readonly Dictionary<string, string> TRIGGER_ALLY_RULES = new Dictionary<string, string>(StringComparer.Ordinal)
        { ["TRY_SEARCH_ALLY_SKILL"] = "SKILL_RANGE" };

        static readonly Dictionary<string, Dictionary<string, string>> TRIGGER_DEVIATIONS = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal)
        {
            ["chess_char_1_04_a"] = new Dictionary<string, string>(StringComparer.Ordinal) { ["skchr_udflow_2"] = "DEFAULT" },
            ["chess_char_1_20_a"] = new Dictionary<string, string>(StringComparer.Ordinal) { ["skchr_liskam_2"] = "DEFAULT" },
            ["chess_char_2_18_a"] = new Dictionary<string, string>(StringComparer.Ordinal)
            { ["skcom_atk_up[3]"] = "DEFAULT", ["skchr_ashlok_2"] = "DEFAULT" },
            ["chess_char_5_08_a"] = new Dictionary<string, string>(StringComparer.Ordinal)
            { ["skchr_horn_2"] = "DEFAULT", ["skchr_horn_3"] = "DEFAULT" },
            ["chess_char_6_03_a"] = new Dictionary<string, string>(StringComparer.Ordinal) { ["skchr_yu_2"] = "SKILL_RANGE" },
        };

        static readonly Dictionary<string, Dictionary<string, string>> STANDIN_TRIGGER_DEVIATIONS =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal)
            {
                ["char_602_cdfend"] = new Dictionary<string, string>(StringComparer.Ordinal)
                { ["skcom_def_up[1]"] = "DEFAULT", ["skcom_def_up[2]"] = "DEFAULT", ["skcom_def_up[3]"] = "DEFAULT" },
                ["char_610_acfend"] = new Dictionary<string, string>(StringComparer.Ordinal)
                { ["skchr_acfend_1"] = "DEFAULT", ["skchr_acfend_2"] = "DEFAULT", ["skchr_acfend_3"] = "DEFAULT" },
            };

        static readonly Dictionary<string, Dictionary<string, string>> UNIT_TRIGGER_CORRECTIONS =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal)
            {
                ["char_300_phenxi"] = new Dictionary<string, string>(StringComparer.Ordinal) { ["skchr_phenxi_1"] = "DEFAULT" },
            };

        static readonly HashSet<string> ACTIVE_RANGE_OVER = new HashSet<string>(StringComparer.Ordinal) { "DEFAULT", "SEARCH" };

        static readonly Dictionary<int, string> SP_TYPE_NAMES = new Dictionary<int, string>
        {
            [1] = "INCREASE_WITH_TIME", [2] = "INCREASE_WHEN_ATTACK",
            [4] = "INCREASE_WHEN_TAKEN_DAMAGE", [8] = "ON_DEPLOY",
        };

        static List<object> ActiveAttackGrid(Dictionary<string, object> skill, List<object> baseGrid)
        {
            string desc = Str(Get(skill, "desc")) ?? "";
            if (!ATTACK_RANGE_CHANGE.IsMatch(desc) || PASSIVE_RANGE_EXPAND.IsMatch(desc)) return null;
            if (Get(skill, "rangeGrid") is List<object> rg && rg.Count > 0) return CopyGrid(rg);
            double raw = Json.Num(Get(Get(skill, "bb"), "ability_range_forward_extend"), 0);
            if (double.IsNaN(raw)) raw = 0;
            double n = JsRound(raw);
            return n > 0 && baseGrid != null && baseGrid.Count > 0
                ? LoadoutRecord.ExtendedGrid(baseGrid, n).Select(c => (object)new List<object> { (double)c.r, (double)c.c }).ToList()
                : null;
        }

        static bool StrictlyContains(List<object> a, List<object> b)
        {
            HashSet<string> KeySet(List<object> g)
            {
                var set = new HashSet<string>(StringComparer.Ordinal);
                foreach (var p in g ?? new List<object>())
                    if (p is List<object> pr && pr.Count >= 2) set.Add(JsStr(pr[0]) + "," + JsStr(pr[1]));
                return set;
            }
            var sa = KeySet(a);
            var sb = KeySet(b);
            return sa.Count > sb.Count && sb.All(sa.Contains);
        }

        static Dictionary<string, object> Trigger(string rule, string rawRule, List<object> customRangeGrid)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["rule"] = rule,
                ["rawRule"] = rawRule,
                ["customRangeGrid"] = customRangeGrid,
            };

        static Dictionary<string, object> ResolveTrigger(Dictionary<string, object> ctx, Dictionary<string, object> character, string charId,
            int skillIdx, Dictionary<string, object> skill, bool op = false, string chessId = null, string unitCharId = null,
            List<object> baseGrid = null)
        {
            var ac = Obj(Get(ctx, "ac")) ?? Dict();
            object triggerRaw = Get(ac, "skillTriggerDataList");
            var rows = triggerRaw is List<object> triggerList ? triggerList
                : (Obj(triggerRaw) ?? Dict()).Values.ToList();
            bool manual = Str(Get(skill, "skillType")) == "MANUAL";
            string subProfessionId = Str(Get(character, "subProfessionId"));
            string profession = Str(Get(character, "profession"));

            Dictionary<string, object> pick = null;
            foreach (var r in rows)
            {
                if (!(r is Dictionary<string, object> rd)) continue;
                if (Str(Get(rd, "charId")) == charId)
                {
                    double si = Num(Get(rd, "skillIndex"));
                    if ((int)si == skillIdx || si == -1) { pick = rd; break; }
                }
            }
            if (pick == null && manual)
                foreach (var r in rows)
                    if (r is Dictionary<string, object> rd && !Truthy(Get(rd, "charId"))
                        && Truthy(Get(rd, "subProfessionId")) && Str(Get(rd, "subProfessionId")) == subProfessionId) { pick = rd; break; }
            if (pick == null && manual)
                foreach (var r in rows)
                    if (r is Dictionary<string, object> rd && !Truthy(Get(rd, "charId")) && !Truthy(Get(rd, "subProfessionId"))
                        && Str(Get(rd, "profession")) == profession) { pick = rd; break; }

            string desc = Str(Get(skill, "desc")) ?? "";
            if (pick == null && op && manual && Get(skill, "rangeGrid") is List<object> srg && srg.Count > 0
                && !ATTACK_RANGE_CHANGE.IsMatch(desc))
                return Trigger("SKILL_RANGE", "DEFAULT", CopyGrid(srg));

            string rawRule = pick != null ? Str(Get(pick, "skillTriggerType")) : "DEFAULT";
            string skillId = Str(Get(skill, "skillId"));
            string correction = null;
            if (unitCharId != null && UNIT_TRIGGER_CORRECTIONS.TryGetValue(unitCharId, out var corr)
                && corr.TryGetValue(skillId ?? "", out var cv)) correction = cv;
            if (correction != null) return Trigger(correction, rawRule, null);

            string deviation = null;
            if (chessId != null)
            {
                if (TRIGGER_DEVIATIONS.TryGetValue(chessId, out var dev) && dev.TryGetValue(skillId ?? "", out var dv)) deviation = dv;
            }
            else if (unitCharId != null)
            {
                if (STANDIN_TRIGGER_DEVIATIONS.TryGetValue(unitCharId, out var dev) && dev.TryGetValue(skillId ?? "", out var dv)) deviation = dv;
                else if (profession == "TANK" && manual && rawRule == "TAKE_DAMAGE") deviation = "DEFAULT";
            }
            if (deviation == "SKILL_RANGE")
            {
                if (!(Get(skill, "rangeGrid") is List<object>)) Warn("trigger deviation " + chessId + " " + skillId + ": SKILL_RANGE without a 技能范围");
                return Trigger(deviation, rawRule, Get(skill, "rangeGrid") is List<object> drg ? CopyGrid(drg) : null);
            }
            if (deviation == null && TRIGGER_ALLY_RULES.TryGetValue(rawRule ?? "", out var allyRule))
            {
                if (!(Get(skill, "rangeGrid") is List<object>)) Warn("skill " + skillId + ": " + rawRule + " without a 技能范围");
                var t = Trigger(allyRule, rawRule, Get(skill, "rangeGrid") is List<object> arg ? CopyGrid(arg) : null);
                t["allies"] = true;
                return t;
            }
            string rule = deviation ?? (TRIGGER_RENAME.TryGetValue(rawRule ?? "", out var renamed) ? renamed : rawRule);
            if (ACTIVE_RANGE_OVER.Contains(rule) && op && manual && baseGrid != null && baseGrid.Count > 0)
            {
                var active = ActiveAttackGrid(skill, baseGrid);
                if (active != null && StrictlyContains(active, baseGrid)) return Trigger("ACTIVE_RANGE", rawRule, active);
            }
            if (deviation != null) return Trigger(deviation, rawRule, null);
            List<object> customRangeGrid = null;
            if (rawRule == "CUSTOM_RANGE_SEARCH_ENEMY")
            {
                string rid = Str(Get(Obj(Get(ac, "skillRangeDict")) ?? Dict(), skillId ?? ""));
                customRangeGrid = RangeGrid(ctx, rid);
                if (customRangeGrid == null) Warn("skill " + skillId + ": CUSTOM_RANGE trigger without skillRangeDict entry");
            }
            return Trigger(rule, rawRule, customRangeGrid);
        }

        static Dictionary<string, object> BuildSkill(Dictionary<string, object> ctx, string skillId, double level,
            Dictionary<string, object> trigger, string label)
        {
            if (string.IsNullOrEmpty(skillId)) return null;
            var s = Get(Get(ctx, "skillTable"), skillId) as Dictionary<string, object>;
            if (s == null) { Warn(label + ": skill " + skillId + " missing from skill_table"); return null; }
            var levels = Arr(Get(s, "levels")) ?? new List<object>();
            int idx = Math.Max(0, Math.Min((int)level, levels.Count) - 1);
            if (idx >= levels.Count || !(levels[idx] is Dictionary<string, object> lv))
            {
                Warn(label + ": skill " + skillId + " has no level " + JsStr(level));
                return null;
            }
            var flat = FlattenBB(Arr(Get(lv, "blackboard")), "skill " + skillId);
            var phBB = Dict();
            phBB["duration"] = Get(lv, "duration");
            foreach (var kv in flat.bb) phBB[kv.Key] = kv.Value;
            var tp = TextPair(Get(lv, "description"), phBB, flat.bbStr, "skill " + skillId);
            var sp = Obj(Get(lv, "spData")) ?? Dict();
            object spTypeRaw = Get(sp, "spType");
            object spType;
            if (spTypeRaw is double sd)
            {
                int code = (int)sd;
                spType = SP_TYPE_NAMES.TryGetValue(code, out var name) ? (object)name : GameLogicShared.JsNum(sd);
            }
            else spType = spTypeRaw;

            var skill = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["skillId"] = skillId,
                ["iconId"] = Truthy(Get(s, "iconId")) ? Get(s, "iconId") : skillId,
                ["name"] = Get(lv, "name"),
                ["level"] = Math.Max(1, Math.Min(level, levels.Count)),
                ["desc"] = tp["desc"],
                ["descRaw"] = tp["descRaw"],
                ["skillType"] = Get(lv, "skillType"),
                ["durationType"] = Get(lv, "durationType"),
                ["duration"] = CleanNumObj(Get(lv, "duration")),
                ["spType"] = spType,
                ["spCost"] = Get(sp, "spCost"),
                ["initSp"] = Get(sp, "initSp"),
                ["maxChargeTime"] = Get(sp, "maxChargeTime"),
                ["increment"] = CleanNumObj(Get(sp, "increment")),
                ["bb"] = flat.bb,
                ["bbStr"] = flat.bbStr,
                ["rangeId"] = Truthy(Get(lv, "rangeId")) ? Get(lv, "rangeId") : null,
                ["rangeGrid"] = RangeGrid(ctx, Str(Get(lv, "rangeId"))),
                ["prefabId"] = Truthy(Get(lv, "prefabId")) ? Get(lv, "prefabId") : skillId,
                ["trigger"] = trigger ?? Trigger("DEFAULT", "DEFAULT", null),
            };
            string strippedDesc = Str(tp["desc"]) ?? "";
            if (PASSIVE_RANGE_EXPAND.IsMatch(strippedDesc) && Get(skill, "rangeGrid") is List<object> rg && rg.Count > 0)
                skill["passiveRange"] = true;
            return skill;
        }

        // ---- 模组 / 特性 / 天赋 --------------------------------------------------------------------

        static (List<object> op, List<object> token) SplitModuleParts(Dictionary<string, object> modulePhase)
        {
            var op = new List<object>();
            var token = new List<object>();
            foreach (var part in Arr(Get(modulePhase, "parts")) ?? new List<object>())
                (Truthy(Get(part, "isToken")) ? token : op).Add(part);
            return (op, token);
        }

        static Dictionary<string, object> ApplyModuleTraitParts(List<object> parts, double phase, double level,
            (Dictionary<string, object> bb, Dictionary<string, object> bbStr) traitBB, object templateIn, string rangeId,
            string label, int potRank = 0)
        {
            object moduleText = null;
            object template = templateIn;
            object range = rangeId;
            var descBB = (bb: new Dictionary<string, object>(traitBB.bb, StringComparer.Ordinal),
                          bbStr: new Dictionary<string, object>(traitBB.bbStr, StringComparer.Ordinal));
            foreach (var part in parts ?? new List<object>())
            {
                var mc = BestCandidate(Arr(Get(Get(part, "overrideTraitDataBundle"), "candidates")), phase, level, potRank);
                if (mc == null) continue;
                var mb = FlattenBB(Arr(Get(mc, "blackboard")), label + " module trait");
                foreach (var kv in mb.bb) traitBB.bb[kv.Key] = kv.Value;
                foreach (var kv in mb.bbStr) traitBB.bbStr[kv.Key] = kv.Value;
                if (Str(Get(part, "target")) != "DISPLAY" || Truthy(Get(mc, "overrideDescripton")))
                {
                    foreach (var kv in mb.bb) descBB.bb[kv.Key] = kv.Value;
                    foreach (var kv in mb.bbStr) descBB.bbStr[kv.Key] = kv.Value;
                }
                if (Truthy(Get(mc, "overrideDescripton"))) template = Get(mc, "overrideDescripton");
                if (Truthy(Get(mc, "additionalDescription"))) moduleText = Get(mc, "additionalDescription");
                if (Truthy(Get(mc, "rangeId"))) range = Get(mc, "rangeId");
            }
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["template"] = template,
                ["moduleText"] = moduleText,
                ["rangeId"] = range,
                ["descBB"] = new Dictionary<string, object>(StringComparer.Ordinal)
                { ["bb"] = descBB.bb, ["bbStr"] = descBB.bbStr },
            };
        }

        static (Dictionary<string, object> trait, Dictionary<string, object> classify) TraitRecord(Dictionary<string, object> ctx,
            Dictionary<string, object> character, double phase, double level, List<object> opParts, string chessId, int potRank = 0)
        {
            var tc = BestCandidate(Arr(Get(Get(character, "trait"), "candidates")), phase, level, potRank);
            var traitBB = FlattenBB(Arr(Get(tc, "blackboard")), chessId + " trait");
            object template = Truthy(Get(tc, "overrideDescripton")) ? Get(tc, "overrideDescripton")
                : Truthy(Get(character, "description")) ? Get(character, "description") : "";
            object rangeId = Truthy(Get(tc, "rangeId")) ? Get(tc, "rangeId") : null;
            var traitMod = ApplyModuleTraitParts(opParts, phase, level, traitBB, template, Str(rangeId), chessId, potRank);
            var descBB = Obj(Get(traitMod, "descBB")) ?? Dict();
            var tp = TextPair(Get(traitMod, "template"), Obj(Get(descBB, "bb")), Obj(Get(descBB, "bbStr")), chessId + " trait");
            string traitRange = Str(Get(traitMod, "rangeId"));
            var trait = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["desc"] = tp["desc"],
                ["descRaw"] = tp["descRaw"],
                ["bb"] = traitBB.bb,
                ["bbStr"] = traitBB.bbStr,
                ["rangeGrid"] = RangeGrid(ctx, traitRange),
            };
            if (Truthy(Get(traitMod, "moduleText")))
            {
                var mp = TextPair(Get(traitMod, "moduleText"), traitBB.bb, traitBB.bbStr, chessId + " module trait");
                trait["moduleDesc"] = mp["desc"];
                trait["moduleDescRaw"] = mp["descRaw"];
                string mdesc = Str(mp["desc"]) ?? "";
                if (Regex.IsMatch(mdesc, "攻击范围扩大")) trait["rangeExpand"] = true;
                if (Regex.IsMatch(mdesc, "集成战略")) trait["modeOnly"] = true;
            }
            return (trait, ClassifyAttack(character, Str(tp["desc"])));
        }

        static Dictionary<string, double> ModuleAttr(Dictionary<string, object> modulePhase)
        {
            var sum = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var b in Arr(Get(modulePhase, "attributeBlackboard")) ?? new List<object>())
            {
                string key = Str(Get(b, "key"));
                if (key == null) continue;
                sum.TryGetValue(key, out double cur);
                sum[key] = cur + Num(Get(b, "value"));
            }
            var outp = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var kv in sum)
            {
                if (!MODULE_ATTR_MAP.TryGetValue(kv.Key, out var f)) { Warn("unmapped module attribute key " + kv.Key); continue; }
                outp[f] = CleanNum(kv.Value);
            }
            return outp;
        }

        static List<object> BaseTalentList(Dictionary<string, object> ctx, Dictionary<string, object> character, double phase, double level,
            string label, int potRank = 0)
        {
            var talents = new List<object>();
            int index = 0;
            foreach (var t in Arr(Get(character, "talents")) ?? new List<object>())
            {
                var c = BestCandidate(Arr(Get(t, "candidates")), phase, level, potRank);
                if (c == null) { index++; continue; }
                var flat = FlattenBB(Arr(Get(c, "blackboard")), label + " talent " + JsStr((double)index));
                var tp = TextPair(Get(c, "description"), flat.bb, flat.bbStr);
                talents.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["index"] = (double)index,
                    ["name"] = Truthy(Get(c, "name")) ? Get(c, "name") : null,
                    ["desc"] = tp["desc"],
                    ["descRaw"] = tp["descRaw"],
                    ["bb"] = flat.bb,
                    ["bbStr"] = flat.bbStr,
                    ["rangeGrid"] = RangeGrid(ctx, Str(Get(c, "rangeId"))),
                    ["tokenKey"] = Truthy(Get(c, "tokenKey")) ? Get(c, "tokenKey") : null,
                    ["hidden"] = Truthy(Get(c, "isHideTalent")),
                    ["fromModule"] = false,
                });
                index++;
            }
            return talents;
        }

        static List<object> ModuleTalentChanges(Dictionary<string, object> ctx, List<object> moduleParts, double modPhase,
            double modLevel, string label, int potRank = 0)
        {
            var outp = new List<object>();
            foreach (var part in moduleParts ?? new List<object>())
            {
                var cands = Arr(Get(Get(part, "addOrOverrideTalentDataBundle"), "candidates"));
                if (cands == null) continue;
                var c = BestCandidate(cands, modPhase, modLevel, potRank);
                if (c == null) continue;
                var flat = FlattenBB(Arr(Get(c, "blackboard")), label + " module talent");
                object text = Truthy(Get(c, "upgradeDescription")) ? Get(c, "upgradeDescription") : Get(c, "description");
                var tp = TextPair(text, flat.bb, flat.bbStr);
                outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["talentIndex"] = Get(c, "talentIndex"),
                    ["name"] = Truthy(Get(c, "name")) ? Get(c, "name") : null,
                    ["desc"] = tp["desc"],
                    ["descRaw"] = tp["descRaw"],
                    ["bb"] = flat.bb,
                    ["bbStr"] = flat.bbStr,
                    ["rangeGrid"] = RangeGrid(ctx, Str(Get(c, "rangeId"))),
                    ["tokenKey"] = Truthy(Get(c, "tokenKey")) ? Get(c, "tokenKey") : null,
                    ["hidden"] = Truthy(Get(c, "isHideTalent")),
                });
            }
            return outp;
        }

        static List<object> MergeTalentChanges(List<object> baseList, List<object> changes)
        {
            var talents = (baseList ?? new List<object>())
                .Select(t => (object)new Dictionary<string, object>(Obj(t) ?? Dict(), StringComparer.Ordinal)).ToList();
            foreach (var ch in changes ?? new List<object>())
            {
                var chd = Obj(ch);
                if (chd == null) continue;
                var rec = Dict();
                rec["index"] = Get(chd, "talentIndex");
                foreach (var key in new[] { "name", "desc", "descRaw", "bb", "bbStr", "rangeGrid", "tokenKey", "hidden" })
                    rec[key] = Get(chd, key);
                rec["fromModule"] = true;
                double ti = Num(Get(chd, "talentIndex"));
                int at = ti >= 0 ? talents.FindIndex(x => Num(Get(x, "index")) == ti) : -1;
                if (at >= 0)
                {
                    var old = Obj(talents[at]);
                    var merged = new Dictionary<string, object>(rec, StringComparer.Ordinal);
                    merged["name"] = Truthy(rec["name"]) ? rec["name"] : Get(old, "name");
                    merged["desc"] = rec["desc"] != null ? rec["desc"] : Get(old, "desc");
                    merged["descRaw"] = rec["descRaw"] != null ? rec["descRaw"] : Get(old, "descRaw");
                    var bb = new Dictionary<string, object>(Obj(Get(old, "bb")) ?? Dict(), StringComparer.Ordinal);
                    foreach (var kv in Obj(rec["bb"]) ?? Dict()) bb[kv.Key] = kv.Value;
                    merged["bb"] = bb;
                    var bbStr = new Dictionary<string, object>(Obj(Get(old, "bbStr")) ?? Dict(), StringComparer.Ordinal);
                    foreach (var kv in Obj(rec["bbStr"]) ?? Dict()) bbStr[kv.Key] = kv.Value;
                    merged["bbStr"] = bbStr;
                    merged["rangeGrid"] = Truthy(rec["rangeGrid"]) ? rec["rangeGrid"] : Get(old, "rangeGrid");
                    merged["tokenKey"] = Truthy(rec["tokenKey"]) ? rec["tokenKey"] : Get(old, "tokenKey");
                    merged["hidden"] = Truthy(Get(old, "hidden")) && Truthy(rec["hidden"]);
                    talents[at] = merged;
                }
                else talents.Add(rec);
            }
            return talents.Where(t =>
            {
                var td = Obj(t);
                return Truthy(Get(td, "name")) || Truthy(Get(td, "desc"))
                    || (Obj(Get(td, "bb")) ?? Dict()).Count > 0 || Truthy(Get(td, "tokenKey"));
            }).ToList();
        }

        // ---- 战斗分类 ------------------------------------------------------------------------------

        static readonly HashSet<string> MELEE_RANGED_SUBPROFS = new HashSet<string>(StringComparer.Ordinal)
        { "lord", "fortress", "shotprotector", "agent", "hookmaster" };
        static readonly HashSet<string> NO_ATTACK_SUBPROFS = new HashSet<string>(StringComparer.Ordinal)
        { "bard", "phalanx", "librator" };

        static Dictionary<string, object> ClassifyAttack(Dictionary<string, object> character, string traitText)
        {
            string prof = Str(Get(character, "profession"));
            string sub = Str(Get(character, "subProfessionId"));
            string trait = traitText ?? "";
            bool skillOnArts = Regex.IsMatch(trait, "技能开启时[^，。；]*法术伤害");
            string dmgType;
            if ((prof == "MEDIC" && sub != "incantationmedic") || sub == "bard") dmgType = "heal";
            else if ((Regex.IsMatch(trait, "法术伤害") && !skillOnArts) || prof == "CASTER") dmgType = "arts";
            else dmgType = "phys";

            string attackKind;
            if (NO_ATTACK_SUBPROFS.Contains(sub ?? "")) attackKind = "none";
            else if (dmgType == "heal") attackKind = "heal";
            else if (Str(Get(character, "position")) == "RANGED" || MELEE_RANGED_SUBPROFS.Contains(sub ?? "")) attackKind = "ranged";
            else attackKind = "melee";

            string projectile = "none";
            if (attackKind == "heal") projectile = "orb";
            else if (attackKind == "ranged") projectile = dmgType == "arts" ? "bolt" : "arrow";

            bool canHitFly = (attackKind == "ranged" && !Regex.IsMatch(trait, "地面敌人") && sub != "fortress") || sub == "skywalker";
            string targetPriority = null;
            if (Regex.IsMatch(trait, "优先攻击空中单位")) targetPriority = "fly";
            else if (Regex.IsMatch(trait, "防御力最低")) targetPriority = "lowestDef";

            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["dmgType"] = dmgType,
                ["attackKind"] = attackKind,
                ["projectile"] = projectile,
                ["canHitFly"] = canHitFly,
                ["targetPriority"] = targetPriority,
            };
        }

        static bool HasE2Art(Dictionary<string, object> ctx, string charId, string kind)
        {
            var a = Get(Get(Get(Get(ctx, "research"), "assets"), "operators"), charId);
            var ak = Get(a, kind);
            if (ak != null) return Truthy(Get(ak, "e2"));
            return (Arr(Get(Get(Get(ctx, "charTable"), charId), "phases")) ?? new List<object>()).Count >= 3;
        }

        static object RarityOf(Dictionary<string, object> character)
        {
            object rarity = Get(character, "rarity");
            string text = rarity is string rs ? rs : JsStr(rarity);
            text = text.Replace("TIER_", "");
            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double n)) return null;
            if (double.IsNaN(n) || n == 0) return null;
            return n;
        }

        // ---- unit 头 / 形态 ------------------------------------------------------------------------

        static string ModuleTypeName(Dictionary<string, object> meta)
            => (Str(Get(meta, "typeName1")) ?? "")
               + (Truthy(Get(meta, "typeName2")) ? "-" + JsStr(Get(meta, "typeName2")) : "");

        static Dictionary<string, object> BuildUnitHead(Dictionary<string, object> ctx, string charId)
        {
            var uniequip = Obj(Get(ctx, "uniequip")) ?? Dict();
            var charTable = Obj(Get(ctx, "charTable")) ?? Dict();
            var character = Obj(Get(charTable, charId));
            var moduleNames = Dict();
            foreach (var id in Arr(Get(Get(uniequip, "charEquip"), charId)) ?? new List<object>())
            {
                string sid = Str(id);
                var meta = Obj(Get(Get(uniequip, "equipDict"), sid ?? ""));
                if (meta == null) continue;
                moduleNames[sid] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = Truthy(Get(meta, "uniEquipName")) ? Get(meta, "uniEquipName") : null,
                    ["typeName"] = ModuleTypeName(meta),
                };
            }
            var subProf = Obj(Get(Get(uniequip, "subProfDict"), Str(Get(character, "subProfessionId")) ?? ""));
            var assets = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["avatar"] = charId,
                ["avatarGolden"] = HasE2Art(ctx, charId, "avatar") ? charId + "_2" : charId,
                ["portrait"] = charId + "_1",
                ["portraitGolden"] = charId + "_" + (HasE2Art(ctx, charId, "portrait") ? "2" : "1"),
                ["spine"] = charId,
                ["subProfIcon"] = "sub_" + JsStr(Get(character, "subProfessionId")) + "_icon",
            };
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["charId"] = charId,
                ["name"] = Get(character, "name"),
                ["appellation"] = Get(character, "appellation"),
                ["rarity"] = RarityOf(character),
                ["profession"] = Get(character, "profession"),
                ["subProfessionId"] = Get(character, "subProfessionId"),
                ["subProfessionName"] = subProf != null && Truthy(Get(subProf, "subProfessionName")) ? Get(subProf, "subProfessionName") : null,
                ["position"] = Get(character, "position"),
                ["nationId"] = Truthy(Get(character, "nationId")) ? Get(character, "nationId") : null,
                ["isNotObtainable"] = Truthy(Get(character, "isNotObtainable")),
                ["assets"] = assets,
                ["moduleNames"] = moduleNames,
            };
        }

        static bool PlaceOnRangedOf(Dictionary<string, object> character, object trait)
        {
            string desc = Get(trait, "desc") is string ds ? ds : "";
            return Str(Get(character, "position")) == "MELEE" && desc.Contains(HighGround.PLACE_ON_RANGED);
        }

        static Dictionary<string, object> BuildUnitForm(Dictionary<string, object> ctx, string charId,
            Dictionary<string, object> status, string chessId = null, int? skillIndex = null)
        {
            var charTable = Obj(Get(ctx, "charTable")) ?? Dict();
            var uniequip = Obj(Get(ctx, "uniequip")) ?? Dict();
            var battleEquip = Obj(Get(ctx, "battleEquip")) ?? Dict();
            var character = Obj(Get(charTable, charId));
            double phase = Num(Get(status, "phase"));
            double level = Num(Get(status, "level"));
            double skillLevel = Num(Get(status, "skillLevel"));
            double equipLevel = Num(Get(status, "equipLevel"));
            int potRank = (int)Num(Get(ctx, "potRank"));
            string label = chessId != null
                ? "chess " + chessId
                : "unit " + charId + "@" + StandIn.StatusKey(status);

            var attrs = WithPotential(character, InterpolateAttrs(character, phase, level), potRank, label);
            if (attrs == null) Warn(label + ": cannot interpolate attributes");
            var stats = StatsFrom(attrs, null);
            var phases = Arr(Get(character, "phases"));
            int pi = (int)phase;
            string rangeId = phases != null && pi >= 0 && pi < phases.Count ? Str(Get(phases[pi], "rangeId")) : null;
            if (!Truthy(rangeId)) rangeId = null;
            var baseRec = TraitRecord(ctx, character, phase, level, new List<object>(), chessId ?? charId, potRank);

            var skills = new List<object>();
            var skillEntries = Arr(Get(character, "skills")) ?? new List<object>();
            for (int i = 0; i < skillEntries.Count; i++)
            {
                var se = Obj(skillEntries[i]);
                string seSkillId = Str(Get(se, "skillId"));
                if (string.IsNullOrEmpty(seSkillId)) continue;
                if (!(skillIndex.HasValue && skillIndex.Value == i) && !Unlocked(Get(se, "unlockCond"), phase, level)) continue;
                var s = BuildSkill(ctx, seSkillId, skillLevel, null, label);
                if (s == null) continue;
                s["trigger"] = ResolveTrigger(ctx, character, charId, i, s, true, chessId, chessId != null ? null : charId,
                    RangeGrid(ctx, rangeId));
                s["index"] = (double)i;
                s["overrideTokenKey"] = Truthy(Get(se, "overrideTokenKey")) ? Get(se, "overrideTokenKey") : null;
                skills.Add(s);
            }

            var talents = MergeTalentChanges(BaseTalentList(ctx, character, phase, level, label, potRank), new List<object>());
            var modules = new List<object>();
            if (equipLevel > 0)
            {
                foreach (var id in Arr(Get(Get(uniequip, "charEquip"), charId)) ?? new List<object>())
                {
                    string mid = Str(id);
                    var meta = Obj(Get(Get(uniequip, "equipDict"), mid ?? ""));
                    if (meta == null || Str(Get(meta, "type")) == "INITIAL") continue;
                    var ph = (Arr(Get(Get(battleEquip, mid), "phases")) ?? new List<object>())
                        .OfType<Dictionary<string, object>>()
                        .FirstOrDefault(p => Num(Get(p, "equipLevel")) == equipLevel);
                    if (ph == null) { Warn(label + ": module " + mid + " has no level " + JsStr(equipLevel) + " (not selectable)"); continue; }
                    var parts = SplitModuleParts(ph);
                    bool hasTraitPart = parts.op.Any(pt =>
                        BestCandidate(Arr(Get(Get(pt, "overrideTraitDataBundle"), "candidates")), phase, level, potRank) != null);
                    var tr = hasTraitPart ? TraitRecord(ctx, character, phase, level, parts.op, chessId ?? charId, potRank) : (trait: (Dictionary<string, object>)null, classify: (Dictionary<string, object>)null);
                    modules.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["uniEquipId"] = mid,
                        ["name"] = Truthy(Get(meta, "uniEquipName")) ? Get(meta, "uniEquipName") : null,
                        ["typeName"] = ModuleTypeName(meta),
                        ["typeIcon"] = Truthy(Get(meta, "typeIcon")) ? Get(meta, "typeIcon") : null,
                        ["icon"] = Truthy(Get(meta, "uniEquipIcon")) ? Get(meta, "uniEquipIcon") : mid,
                        ["level"] = equipLevel,
                        ["attr"] = ModuleAttr(ph).ToDictionary(kv => kv.Key, kv => (object)kv.Value),
                        ["traitOverride"] = tr.trait,
                        ["talentChanges"] = ModuleTalentChanges(ctx, parts.op, phase, level, label, potRank),
                    });
                }
            }

            var displayTokens = (Obj(Get(character, "displayTokenDict")) ?? Dict()).Keys.Cast<object>().ToList();
            var tokenIds = new List<string>();
            foreach (var d in displayTokens) tokenIds.Add(Str(d));
            foreach (var s in skills) tokenIds.Add(Str(Get(s, "overrideTokenKey")));
            foreach (var t in talents) tokenIds.Add(Str(Get(t, "tokenKey")));
            foreach (var m in modules)
                foreach (var t in Arr(Get(m, "talentChanges")) ?? new List<object>())
                    tokenIds.Add(Str(Get(t, "tokenKey")));
            var seenTok = new HashSet<string>(StringComparer.Ordinal);
            var tokens = new List<object>();
            foreach (var id in tokenIds)
            {
                if (string.IsNullOrEmpty(id) || !charTable.ContainsKey(id)) continue;
                if (seenTok.Add(id)) tokens.Add(id);
            }
            tokens.Sort((a, b) => NaturalCmp(Str(a), Str(b)));

            var form = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["status"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["phase"] = Get(status, "phase"),
                    ["level"] = Get(status, "level"),
                    ["skillLevel"] = Get(status, "skillLevel"),
                    ["equipLevel"] = Get(status, "equipLevel"),
                },
                ["stats"] = stats,
                ["immunities"] = stats != null ? ImmunitiesOf(attrs) : null,
                ["rangeId"] = rangeId,
                ["rangeGrid"] = RangeGrid(ctx, rangeId),
            };
            foreach (var kv in baseRec.classify) form[kv.Key] = kv.Value;
            form["trait"] = baseRec.trait;
            form["skills"] = skills;
            form["talents"] = talents;
            form["displayTokens"] = displayTokens;
            form["tokens"] = tokens;
            if (equipLevel > 0) form["modules"] = modules;
            if (PlaceOnRangedOf(character, baseRec.trait)) form["placeOnRanged"] = true;
            return form;
        }

        /// <summary>`deriveOfficialUnit(tables, charId, statuses)`：全潜能、调用方给的练度，不选模组。</summary>
        public static Dictionary<string, object> DeriveOfficialUnit(Dictionary<string, object> tables, string charId, List<object> statuses)
        {
            var ctx = Dict();
            ctx["ac"] = Dict();
            ctx["research"] = Dict();
            ctx["uniequip"] = Dict();
            ctx["battleEquip"] = Dict();
            foreach (var kv in tables ?? new Dictionary<string, object>()) ctx[kv.Key] = kv.Value;
            ctx["potRank"] = (double)Potential.FULL_RANK;

            var character = Obj(Get(Get(ctx, "charTable"), charId));
            if (character == null) throw new Exception("official character " + charId + " missing");

            var unit = BuildUnitHead(ctx, charId);
            unit["forms"] = Dict();
            unit["tags"] = Get(character, "tagList") ?? new List<object>();

            foreach (var statusObj in statuses ?? new List<object>())
            {
                var status = Obj(statusObj) ?? Dict();
                double phase = Num(Get(status, "phase"));
                double level = Num(Get(status, "level"));
                var phases = Arr(Get(character, "phases"));
                int pi = (int)phase;
                if (phases == null || pi < 0 || pi >= phases.Count
                    || (Arr(Get(phases[pi], "attributesKeyFrames")) ?? new List<object>()).Count == 0)
                    throw new Exception("official attributes missing for " + charId + " phase " + JsStr(Get(status, "phase")));
                foreach (var s in Arr(Get(character, "skills")) ?? new List<object>())
                {
                    string sid = Str(Get(s, "skillId"));
                    if (string.IsNullOrEmpty(sid) || !Unlocked(Get(s, "unlockCond"), phase, level)) continue;
                    if ((Arr(Get(Get(Get(ctx, "skillTable"), sid), "levels")) ?? new List<object>()).Count == 0)
                        throw new Exception("official skill " + sid + " missing for " + charId);
                }
                var f = BuildUnitForm(ctx, charId, status);
                if (f["stats"] == null || f["rangeGrid"] == null || ((List<object>)f["skills"]).Count == 0)
                    throw new Exception("official stats, range or skills missing for " + charId);
                ((Dictionary<string, object>)unit["forms"])[StandIn.StatusKey(status)] = f;
            }
            return unit;
        }
    }
}
