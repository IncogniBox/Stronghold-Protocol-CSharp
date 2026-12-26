// Stronghold.Sim / ChessAuthoring.cs
//
// 逐行移植自原工程 shared/chessAuthoring.js：工坊 **干员（chess）** 的作者层 —— 词表、攻击分类推导、id 对、
// spec → 普通+精锐两条记录、记录 → spec、以及记录校验（含模组、潜能链与特质授予）。
//
// 依赖三处已移植的判据：LoadoutRecord.ComposeStats / ComposeTalents、Potential.TalentAtRank / FULL_RANK、
// 逐行移植自原工程 shared/chessAuthoring.js（0.4：trait.grantsBonds 随 shared/morph.js 一并退场）
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class ChessAuthoring
    {
        public static readonly List<string> PROFESSIONS = new List<string>
        {
            "WARRIOR", "SNIPER", "CASTER", "MEDIC", "SUPPORT", "TANK", "SPECIAL", "PIONEER",
        };

        public static readonly Dictionary<string, object> PROFESSION_NAMES = KitShared.M(
            "WARRIOR", KitShared.M("zh", "近卫", "en", "Guard"),
            "SNIPER", KitShared.M("zh", "狙击", "en", "Sniper"),
            "CASTER", KitShared.M("zh", "术师", "en", "Caster"),
            "MEDIC", KitShared.M("zh", "医疗", "en", "Medic"),
            "SUPPORT", KitShared.M("zh", "辅助", "en", "Supporter"),
            "TANK", KitShared.M("zh", "重装", "en", "Defender"),
            "SPECIAL", KitShared.M("zh", "特种", "en", "Specialist"),
            "PIONEER", KitShared.M("zh", "先锋", "en", "Vanguard"));

        public static readonly Dictionary<string, object> POSITION_NAMES = KitShared.M(
            "MELEE", KitShared.M("zh", "近战", "en", "Melee"),
            "RANGED", KitShared.M("zh", "远程", "en", "Ranged"));

        public static readonly List<string> DMG_TYPES = new List<string> { "phys", "arts", "heal", "true", "element" };
        public static readonly List<string> ATTACK_KINDS = new List<string> { "melee", "ranged", "none", "heal" };
        public static readonly List<string> PROJECTILES = new List<string> { "none", "arrow", "bolt", "orb" };

        public static readonly List<string> MODULE_ATTR_KEYS = new List<string>
        {
            "maxHp", "atk", "def", "res", "aspd", "cost", "blockCnt", "respawnTime",
        };

        public static readonly Dictionary<string, object> SUBPROF_ATTACK_KIND = KitShared.M(
            "bard", "none", "phalanx", "none", "librator", "none",
            "lord", "ranged", "fortress", "ranged", "shotprotector", "ranged", "agent", "ranged", "hookmaster", "ranged");

        public static readonly List<string> NO_HIT_FLY = new List<string> { "fortress", "skywalker" };

        public static readonly List<string> GENERIC_BB_KEYS = new List<string>
        {
            "atk", "def", "max_hp", "attack_speed", "base_attack_time", "magic_resistance", "damage_scale", "block_cnt",
            "taunt_level", "damage_resistance", "hp_recovery_per_sec", "hp_recovery_per_sec_by_max_hp_ratio", "sp_recovery_per_sec",
            "magic_resist_penetrate_fixed", "def_penetrate_fixed", "ability_range_forward_extend",
            "max_target", "atk_scale", "heal_scale", "times", "range_radius",
            "trigger_time", "ammo", "cnt", "duration",
            "stun", "cold", "sleep", "fear", "sluggish", "root", "unmovable",
            "ep_damage_ratio", "shield_max_hp_ratio", "hp_ratio", "shield_max_duration", "force", "aoe_cd", "prob",
        };

        public static readonly List<string> BB_ATTACK_ONLY_KEYS = new List<string> { "range_radius" };
        public static readonly List<string> BB_PLAIN_ONLY_KEYS = new List<string> { "duration", "aoe_cd" };

        public static readonly List<string> SKILL_TYPES = new List<string> { "MANUAL", "AUTO", "PASSIVE" };
        public static readonly List<string> DURATION_TYPES = new List<string> { "NONE", "AMMO" };
        public static readonly List<string> SP_TYPES = new List<string>
        {
            "INCREASE_WITH_TIME", "INCREASE_WHEN_ATTACK", "INCREASE_WHEN_TAKEN_DAMAGE", "ON_DEPLOY",
        };

        public static readonly List<string> TRIGGER_RULES = new List<string>
        {
            "DEFAULT", "SKILL_RANGE", "TAKE_DAMAGE", "SP_FULL", "SEARCH", "CUSTOM_RANGE",
        };
        public static readonly List<string> KNOWN_CUSTOM_TRIGGER_RULES = new List<string>
        {
            "GDGLOW_SKILL_2", "MLYSS_WTRMAN", "ACTIVE_RANGE", "AUTO_STOP",
        };
        public static readonly Regex TRIGGER_RULE_RE = new Regex("^[A-Z][A-Z0-9_]{0,47}$", RegexOptions.CultureInvariant);

        public static readonly List<object> DEFAULT_MELEE_RANGE = new List<object>
        {
            KitShared.L(0.0, 0.0), KitShared.L(0.0, 1.0),
        };
        public static readonly List<object> DEFAULT_RANGED_RANGE = new List<object>
        {
            KitShared.L(1.0, 0.0), KitShared.L(1.0, 1.0), KitShared.L(1.0, 2.0),
            KitShared.L(0.0, 0.0), KitShared.L(0.0, 1.0), KitShared.L(0.0, 2.0), KitShared.L(0.0, 3.0),
            KitShared.L(-1.0, 0.0), KitShared.L(-1.0, 1.0), KitShared.L(-1.0, 2.0),
        };

        static readonly Dictionary<string, object> TIER_DEFAULTS = KitShared.M(
            "1", KitShared.M("price", 2.0, "rarity", 1.0),
            "2", KitShared.M("price", 3.0, "rarity", 2.0),
            "3", KitShared.M("price", 3.0, "rarity", 3.0),
            "4", KitShared.M("price", 3.0, "rarity", 4.0),
            "5", KitShared.M("price", 4.0, "rarity", 5.0),
            "6", KitShared.M("price", 4.0, "rarity", 6.0),
            "7", KitShared.M("price", 5.0, "rarity", 6.0));

        /// <summary>7 阶的练度口径（官方经济表只有 1–6 阶）。</summary>
        public static readonly Dictionary<string, object> TIER7 = KitShared.M(
            "price", 5.0,
            "sellPrice", 1.0,
            "status", KitShared.M(
                "normal", KitShared.M("phase", 2.0, "level", 70.0, "skillLevel", 7.0, "equipLevel", 1.0),
                "golden", KitShared.M("phase", 2.0, "level", 90.0, "skillLevel", 10.0, "equipLevel", 3.0)));

        static readonly object Undefined = new object();

        static readonly Regex SLUG_BAD = new Regex("[^a-z0-9_]+", RegexOptions.CultureInvariant);
        static readonly Regex AB_SUFFIX = new Regex("_[ab]$", RegexOptions.CultureInvariant);
        static readonly Regex ID_RE = new Regex("^[A-Za-z0-9_\\-.:]{1,64}$", RegexOptions.CultureInvariant);
        static readonly Regex ARTS_TRAIT_RE = new Regex("法术伤害", RegexOptions.CultureInvariant);

        // ---- 小工具 ----

        static bool IsPlainObj(object v) => DataUtils.IsPlain(v);
        static bool IsFin(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d);
        static double Num(object v) => v is double d ? d : double.NaN;
        static object Get(object o, string k) => o is Dictionary<string, object> d ? Json.Get(d, k) : null;
        static bool Has(object o, string k) => o is Dictionary<string, object> d && d.ContainsKey(k);
        static string JsStr(object v)
            => ReferenceEquals(v, Undefined) ? "undefined" : v == null ? "null" : DataUtils.JsString(v);
        static double JsRound(double v) => Math.Floor(v + 0.5);

        static bool IsIntIn(object v, double lo, double hi)
            => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d && d >= lo && d <= hi;

        static bool IsPairGrid(object g)
            => g is List<object> list && list.Count > 0 && list.All(p =>
                p is List<object> pair && pair.Count == 2 && IsIntIn(pair[0], double.MinValue, double.MaxValue)
                && IsIntIn(pair[1], double.MinValue, double.MaxValue));

        static List<object> CopyPairs(object g)
            => g is List<object> list ? list.Select(p => (object)((List<object>)p).ToList()).ToList() : null;

        /// <summary>JS 的 `String(v || fallback)`。</summary>
        static string StrOr(object v, string fallback) => Json.Truthy(v) ? DataUtils.JsString(v) : fallback;

        // ---- 黑板键 ----

        /// <summary>黑板键的基名（只剥一层 attack@ / skill@）。</summary>
        public static string BbKeyBase(object key)
        {
            var s = key == null ? "null" : DataUtils.JsString(key);
            if (s.StartsWith("attack@", StringComparison.Ordinal)) return s.Substring(7);
            if (s.StartsWith("skill@", StringComparison.Ordinal)) return s.Substring(6);
            return s;
        }

        public static bool IsKnownBbKey(object key) => GENERIC_BB_KEYS.Contains(BbKeyBase(key));

        /// <summary>一个黑板键有什么问题（unknown / attack-only / plain-only），没问题返回 null。</summary>
        public static string BbKeyProblem(object key)
        {
            var s = key == null ? "null" : DataUtils.JsString(key);
            var form = s.StartsWith("attack@", StringComparison.Ordinal) ? "attack"
                : s.StartsWith("skill@", StringComparison.Ordinal) ? "skill" : "plain";
            var bas = BbKeyBase(s);
            if (!GENERIC_BB_KEYS.Contains(bas)) return "unknown";
            if (BB_ATTACK_ONLY_KEYS.Contains(bas) && form != "attack") return "attack-only";
            if (BB_PLAIN_ONLY_KEYS.Contains(bas) && form != "plain") return "plain-only";
            return null;
        }

        // ---- 分类 / id ----

        /// <summary>按职业与分支推导攻击分类（镜像 docs/DATA.md §2.1）。</summary>
        public static Dictionary<string, object> Classify(object input)
        {
            var sub = Get(input, "subProfessionId") is string ss ? ss : "";
            var pos = StrOr(Get(input, "position"), "MELEE").ToUpperInvariant();
            var prof = StrOr(Get(input, "profession"), "WARRIOR").ToUpperInvariant();
            var traitDesc = Get(input, "traitDesc") is string td ? td : "";
            var dmgType = (prof == "MEDIC" && sub != "incantationmedic") || sub == "bard" ? "heal"
                : (prof == "CASTER" || ARTS_TRAIT_RE.IsMatch(traitDesc)) ? "arts"
                    : "phys";
            string attackKind;
            if (Get(SUBPROF_ATTACK_KIND, sub) is string ak) attackKind = ak;
            else attackKind = dmgType == "heal" ? "heal" : (pos == "RANGED" ? "ranged" : "melee");
            bool canHitFly = attackKind == "ranged" && !NO_HIT_FLY.Contains(sub);
            var projectile = attackKind == "none" || attackKind == "melee" ? "none"
                : dmgType == "heal" ? "orb" : dmgType == "arts" ? "bolt" : "arrow";
            return KitShared.M("dmgType", dmgType, "attackKind", attackKind, "projectile", projectile,
                "canHitFly", canHitFly);
        }

        /// <summary>`chess_ws_<slug>_a` / `_b` from a slug or an id。</summary>
        public static Dictionary<string, object> ChessIds(object idOrSlug)
        {
            string raw = Json.Truthy(idOrSlug) ? DataUtils.JsString(idOrSlug) : "";
            raw = JsTrim(raw).ToLowerInvariant();
            raw = SLUG_BAD.Replace(raw, "_").Trim('_');
            const string Prefix = "chess_ws_";
            var slug = raw.StartsWith(Prefix, StringComparison.Ordinal) ? AB_SUFFIX.Replace(raw.Substring(Prefix.Length), "") : raw;
            if (slug.Length == 0) return null;
            return KitShared.M("slug", slug, "base", Prefix + slug + "_a", "golden", Prefix + slug + "_b");
        }

        /// <summary>覆盖模式的 id 对（官方 id 原样保留）。</summary>
        public static Dictionary<string, object> OverrideChessIds(object rec)
        {
            if (!IsPlainObj(rec)) return null;
            var id = Get(rec, "chessId") is string cs && cs.Length > 0 ? cs : null;
            if (id == null) return null;
            var baseId = Get(rec, "baseId") is string bs && bs.Length > 0 ? bs : id;
            var golden = Get(rec, "goldenId") is string gs && gs.Length > 0 ? gs : null;
            return KitShared.M("slug", baseId, "base", baseId, "golden", golden);
        }

        static string JsTrim(string s)
        {
            int a = 0, b = s.Length;
            while (a < b && JsSpace(s[a])) a++;
            while (b > a && JsSpace(s[b - 1])) b--;
            return s.Substring(a, b - a);
        }

        static bool JsSpace(char ch)
            => ch == ' ' || ch == '\t' || ch == '\n' || ch == '\v' || ch == '\f' || ch == '\r'
               || ch == '\u00A0' || ch == '\u1680' || (ch >= '\u2000' && ch <= '\u200A')
               || ch == '\u2028' || ch == '\u2029' || ch == '\u202F' || ch == '\u205F' || ch == '\u3000' || ch == '\uFEFF';

        // ---- 潜能链 ----

        static bool SameValue(object a, object b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a is List<object> al || b is List<object>)
            {
                if (!(a is List<object> la) || !(b is List<object> lb)) return false;
                if (la.Count != lb.Count) return false;
                for (int i = 0; i < la.Count; i++) if (!SameValue(la[i], lb[i])) return false;
                return true;
            }
            if (a is Dictionary<string, object> da && b is Dictionary<string, object> db)
            {
                if (da.Count != db.Count) return false;
                foreach (var kv in da)
                    if (!db.TryGetValue(kv.Key, out var bv) || !SameValue(kv.Value, bv)) return false;
                return true;
            }
            if (a is double x && b is double y) return !double.IsNaN(x) && x.Equals(y);
            if (a == null || b == null) return a == null && b == null;
            return Equals(a, b);
        }

        static Dictionary<string, object> ChainTalent(List<object> vals, int hi)
        {
            var node = (Dictionary<string, object>)vals[hi];
            int m = hi;
            while (m > 0 && SameValue(vals[m - 1], node)) m--;
            if (m == 0) return node;
            var below = ChainTalent(vals, m - 1);
            var part = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in below)
                if (kv.Key == "potMin" || kv.Key == "potBelow" || !SameValue(kv.Value, Json.Get(node, kv.Key)))
                    part[kv.Key] = kv.Value;
            var outp = new Dictionary<string, object>(node, StringComparer.Ordinal) { ["potMin"] = (double)m, ["potBelow"] = part };
            return outp;
        }

        static List<object> ComposeTalentsWithPotential(List<object> baseList, List<object> changes)
        {
            var top = LoadoutRecord.ComposeTalents(baseList, changes);
            var base0 = baseList ?? new List<object>();
            var ch0 = changes ?? new List<object>();
            var ranks = new List<List<object>>();
            for (int r = 0; r < Potential.FULL_RANK; r++)
                ranks.Add(LoadoutRecord.ComposeTalents(
                    base0.Select(t => Potential.TalentAtRank(t, r)).ToList(),
                    ch0.Select(t => Potential.TalentAtRank(t, r)).ToList()));
            ranks.Add(top);
            string Shape(List<object> l) => string.Join(",", l.Select(t => JsStr(Get(t, "index"))));
            var topShape = Shape(top);
            if (!ranks.All(l => l.Count == top.Count && Shape(l) == topShape)) return top;
            var outp = new List<object>();
            for (int i = 0; i < top.Count; i++)
                outp.Add(ChainTalent(ranks.Select(l => l[i]).ToList(), Potential.FULL_RANK));
            return outp;
        }

        // ---- spec → 记录 ----

        public static Dictionary<string, object> DeriveChessRecord(object spec, object overrideIds = null)
        {
            var errors = new List<object>();
            var warnings = new List<object>();
            void Req(bool cond, string field, string code, string message, string hint = null)
            {
                if (cond) return;
                errors.Add(KitShared.M("field", field, "code", code, "message", message, "hint", hint));
            }

            if (!(spec is Dictionary<string, object> sp))
            {
                return KitShared.M("ok", false, "errors", new List<object>
                {
                    KitShared.M("field", "", "code", "NOT_AN_OBJECT", "message", "spec must be a JSON object"),
                });
            }

            Dictionary<string, object> ids;
            if (IsPlainObj(overrideIds) && Get(overrideIds, "slug") is string os
                && Get(overrideIds, "base") is string ob && ob.Length > 0)
            {
                ids = KitShared.M("slug", os, "base", ob,
                    "golden", Get(overrideIds, "golden") is string og && og.Length > 0 ? og : ob + "_b");
            }
            else ids = ChessIds(Get(sp, "id"));
            Req(ids != null, "id", "BAD_ID", "id must contain at least one letter or digit", "e.g. \"abyss_hunter\"");
            var nameVal = Get(sp, "name");
            Req(nameVal is string nm && JsTrim(nm).Length > 0, "name", "MISSING", "name is required");
            Req(IsIntIn(Get(sp, "tier"), 1, 7), "tier", "BAD_TIER", "tier must be an integer 1..7");
            Req(PROFESSIONS.Contains(StrOr(Get(sp, "profession"), "").ToUpperInvariant()), "profession", "BAD_PROFESSION",
                "profession must be one of " + string.Join(", ", PROFESSIONS));
            Req(new[] { "MELEE", "RANGED" }.Contains(StrOr(Get(sp, "position"), "").ToUpperInvariant()), "position", "BAD_POSITION",
                "position must be MELEE or RANGED");
            var statsIn = Get(sp, "stats") as Dictionary<string, object>;
            foreach (var state in new[] { "normal", "golden" })
            {
                var st = statsIn != null ? Get(statsIn, state) as Dictionary<string, object> : null;
                Req(st != null, "stats." + state, "MISSING", "stats." + state + " is required",
                    "both the normal and the elite state need numbers");
                if (st == null) continue;
                Req(IsFin(Get(st, "maxHp")) && Num(Get(st, "maxHp")) > 0, "stats." + state + ".maxHp", "BAD_NUMBER",
                    "maxHp must be a positive number");
                foreach (var k in new[] { "atk", "def" })
                    Req(IsFin(Get(st, k)) && Num(Get(st, k)) >= 0, "stats." + state + "." + k, "BAD_NUMBER",
                        k + " must be a number >= 0");
                Req(IsFin(Get(st, "res")) && Num(Get(st, "res")) >= 0 && Num(Get(st, "res")) <= 100, "stats." + state + ".res",
                    "BAD_NUMBER", "res must be 0..100");
                Req(IsFin(Get(st, "bat")) && Num(Get(st, "bat")) > 0, "stats." + state + ".bat", "BAD_NUMBER",
                    "bat (base attack time, seconds) must be > 0");
                Req(IsFin(Get(st, "cost")) && Num(Get(st, "cost")) >= 0, "stats." + state + ".cost", "BAD_NUMBER",
                    "cost (DP) must be a number >= 0");
                Req(IsIntIn(Get(st, "blockCnt"), 0, 9), "stats." + state + ".blockCnt", "BAD_NUMBER", "blockCnt must be an integer 0..9");
            }
            var sk = Get(sp, "skill") as Dictionary<string, object>;
            if (sk != null)
            {
                if (sk.ContainsKey("skillType"))
                    Req(SKILL_TYPES.Contains(StrOr(Get(sk, "skillType"), "").ToUpperInvariant()), "skill.skillType", "BAD_ENUM",
                        "skillType must be one of " + string.Join(", ", SKILL_TYPES));
                if (sk.ContainsKey("spType"))
                    Req(SP_TYPES.Contains(StrOr(Get(sk, "spType"), "").ToUpperInvariant()), "skill.spType", "BAD_ENUM",
                        "spType must be one of " + string.Join(", ", SP_TYPES));
                if (sk.ContainsKey("triggerRule"))
                    Req(TRIGGER_RULE_RE.IsMatch(StrOr(Get(sk, "triggerRule"), "").ToUpperInvariant()), "skill.triggerRule", "BAD_ENUM",
                        "triggerRule must be UPPER_SNAKE (e.g. DEFAULT, SP_FULL, GDGLOW_SKILL_2)");
                if (Get(sk, "bb") is Dictionary<string, object> skbb)
                {
                    foreach (var key in skbb.Keys)
                    {
                        var problem = BbKeyProblem(key);
                        if (problem == "unknown")
                            warnings.Add("skill.bb[\"" + key + "\"] is not a key the generic kit reads — it will do nothing without a hand-written kit (kits/<chessId>.js). See the key list in docs/prompts/operator-pack.md.");
                        else if (problem == "attack-only")
                            warnings.Add("skill.bb[\"" + key + "\"] is read only as \"attack@" + key + "\" (generic.js) — the plain spelling does nothing.");
                        else if (problem == "plain-only")
                            warnings.Add("skill.bb[\"" + key + "\"] is read only in its plain form (generic.js) — an attack@/skill@ prefix does nothing.");
                    }
                }
            }
            if (errors.Count > 0) return KitShared.M("ok", false, "errors", errors);

            double tier = Num(Get(sp, "tier"));
            var prof = DataUtils.JsString(Get(sp, "profession")).ToUpperInvariant();
            var position = DataUtils.JsString(Get(sp, "position")).ToUpperInvariant();
            var sub = Get(sp, "subProfessionId") is string subS ? subS : null;
            var clsRaw = Classify(KitShared.M("profession", prof, "subProfessionId", sub, "position", position,
                "traitDesc", StrOr(Get(sp, "traitDesc"), "")));

            string Pick(object v, List<string> allowed, object derived, string field)
            {
                if (v == null || (v is string vs0 && vs0.Length == 0)) return (string)derived;
                var want = DataUtils.JsString(v).ToLowerInvariant();
                if (!allowed.Contains(want))
                {
                    errors.Add(KitShared.M("field", field, "code", "BAD_ENUM",
                        "message", field + " must be one of " + string.Join(", ", allowed)));
                    return (string)derived;
                }
                if (want != (string)derived)
                    warnings.Add(field + " 覆盖了按职业与分支推导的值（" + derived + " → " + want + "）");
                return want;
            }

            object forceFly = Get(sp, "canHitFly") == null ? null : (object)(Get(sp, "canHitFly") is bool cf && cf);
            if (forceFly != null && (bool)forceFly != (bool)clsRaw["canHitFly"])
                warnings.Add("canHitFly 覆盖了按职业与分支推导的值（" + JsStr(clsRaw["canHitFly"]) + " → " + JsStr(forceFly) + "）");
            var cls = KitShared.M(
                "dmgType", Pick(Get(sp, "dmgType"), DMG_TYPES, clsRaw["dmgType"], "dmgType"),
                "attackKind", Pick(Get(sp, "attackKind"), ATTACK_KINDS, clsRaw["attackKind"], "attackKind"),
                "projectile", Pick(Get(sp, "projectile"), PROJECTILES, clsRaw["projectile"], "projectile"),
                "canHitFly", forceFly == null ? clsRaw["canHitFly"] : forceFly);
            if (errors.Count > 0) return KitShared.M("ok", false, "errors", errors);

            object rangeGrid = IsPairGrid(Get(sp, "rangeGrid")) ? Get(sp, "rangeGrid")
                : ((string)cls["attackKind"] == "melee" || (string)cls["attackKind"] == "none" ? DEFAULT_MELEE_RANGE : DEFAULT_RANGED_RANGE);
            var td = (Dictionary<string, object>)TIER_DEFAULTS[DataUtils.JsString(tier)];
            var spine = Get(sp, "assetsSpine") is string asp && Json.Truthy(asp) ? asp
                : Get(sp, "assetsAvatar") is string aav && Json.Truthy(aav) ? aav : null;
            if (spine == null)
                warnings.Add("no assetsSpine: the operator renders with the fallback look. Reusing an existing spine id is the only way to get real art without shipping assets.");

            double Tier7StatusValue(string quality, string key)
                => Json.Get((Dictionary<string, object>)((Dictionary<string, object>)TIER7["status"])[quality], key) is double v ? v : 0;

            Dictionary<string, object> StatusOf(bool golden)
            {
                if (tier == 7)
                {
                    var st7 = (Dictionary<string, object>)TIER7["status"];
                    return new Dictionary<string, object>((Dictionary<string, object>)st7[golden ? "golden" : "normal"], StringComparer.Ordinal);
                }
                return golden
                    ? KitShared.M("phase", 2.0, "level", 60.0, "skillLevel", 7.0, "equipLevel", 0.0)
                    : KitShared.M("phase", 2.0, "level", 1.0, "skillLevel", 4.0, "equipLevel", 0.0);
            }

            Dictionary<string, object> NormStats(Dictionary<string, object> st) => KitShared.M(
                "maxHp", JsRound(Num(Get(st, "maxHp"))), "atk", JsRound(Num(Get(st, "atk"))),
                "def", JsRound(Num(Get(st, "def"))), "res", Get(st, "res"),
                "cost", JsRound(Num(Get(st, "cost"))), "blockCnt", Get(st, "blockCnt"), "bat", Get(st, "bat"),
                "aspd", IsFin(Get(st, "aspd")) ? Get(st, "aspd") : 100.0,
                "respawnTime", IsFin(Get(st, "respawnTime")) ? Get(st, "respawnTime") : 70.0,
                "spRecovery", IsFin(Get(st, "spRecovery")) ? Get(st, "spRecovery") : 1.0,
                "hpRecoveryPerSec", IsFin(Get(st, "hpRecoveryPerSec")) ? Get(st, "hpRecoveryPerSec") : 0.0,
                "moveSpeed", IsFin(Get(st, "moveSpeed")) ? Get(st, "moveSpeed") : 1.0,
                "tauntLevel", IsFin(Get(st, "tauntLevel")) ? Get(st, "tauntLevel") : 0.0,
                "massLevel", IsFin(Get(st, "massLevel")) ? Get(st, "massLevel") : 0.0,
                "deployLimit", 1.0, "deckStack", 0.0);

            Dictionary<string, object> SkillRecord(bool golden)
            {
                if (sk == null) return null;
                var rec = KitShared.M(
                    "skillId", "skchr_ws_" + ids["slug"], "iconId", null,
                    "name", Json.Truthy(Get(sk, "name")) ? Get(sk, "name") : nameVal,
                    "level", tier == 7
                        ? Tier7StatusValue(golden ? "golden" : "normal", "skillLevel")
                        : (golden ? 7.0 : 4.0),
                    "desc", Get(sk, "desc") is string ds && Json.Truthy(ds) ? ds : "",
                    "descRaw", Get(sk, "desc") is string dsr && Json.Truthy(dsr) ? dsr : "",
                    "skillType", StrOr(Get(sk, "skillType"), "MANUAL").ToUpperInvariant(),
                    "durationType", StrOr(Get(sk, "durationType"), "NONE").ToUpperInvariant(),
                    "duration", IsFin(Get(sk, "duration")) ? Get(sk, "duration") : 0.0,
                    "spType", StrOr(Get(sk, "spType"), "INCREASE_WITH_TIME").ToUpperInvariant(),
                    "spCost", IsFin(Get(sk, "spCost")) ? Get(sk, "spCost") : 0.0,
                    "initSp", IsFin(Get(sk, "initSp")) ? Get(sk, "initSp") : 0.0,
                    "maxChargeTime", IsIntIn(Get(sk, "maxChargeTime"), 1, 9) ? Get(sk, "maxChargeTime") : 1.0,
                    "increment", 1.0,
                    "bb", Get(sk, "bb") is Dictionary<string, object> skb ? new Dictionary<string, object>(skb) : new Dictionary<string, object>(StringComparer.Ordinal),
                    "bbStr", new Dictionary<string, object>(StringComparer.Ordinal),
                    "rangeId", null,
                    "rangeGrid", IsPairGrid(Get(sk, "rangeGrid")) ? Get(sk, "rangeGrid") : null,
                    "prefabId", null, "overrideTokenKey", null,
                    "trigger", KitShared.M(
                        "rule", StrOr(Get(sk, "triggerRule"), "DEFAULT").ToUpperInvariant(),
                        "rawRule", StrOr(Get(sk, "triggerRule"), "DEFAULT").ToUpperInvariant(),
                        "customRangeGrid", null),
                    "index", 0.0);
                rec["isDefault"] = true;
                return rec;
            }

            List<object> TalentList(object listObj)
            {
                var list = listObj as List<object> ?? new List<object>();
                var outp = new List<object>();
                for (int i = 0; i < list.Count; i++)
                {
                    var t = list[i];
                    var d = KitShared.M(
                        "index", IsIntIn(Get(t, "index"), double.MinValue, double.MaxValue) ? Get(t, "index") : (double)i,
                        "name", Json.Truthy(Get(t, "name")) ? Get(t, "name") : null,
                        "desc", Json.Truthy(Get(t, "desc")) ? Get(t, "desc") : null,
                        "descRaw", Get(t, "descRaw") is string dr && dr.Length > 0 ? dr : (Json.Truthy(Get(t, "desc")) ? Get(t, "desc") : null),
                        "bb", Get(t, "bb") is Dictionary<string, object> tbb ? new Dictionary<string, object>(tbb) : new Dictionary<string, object>(StringComparer.Ordinal),
                        "bbStr", Get(t, "bbStr") is Dictionary<string, object> tbs ? new Dictionary<string, object>(tbs) : new Dictionary<string, object>(StringComparer.Ordinal),
                        "rangeGrid", IsPairGrid(Get(t, "rangeGrid")) ? CopyPairs(Get(t, "rangeGrid")) : null,
                        "tokenKey", Get(t, "tokenKey") is string tk && tk.Length > 0 ? tk : null,
                        "hidden", Get(t, "hidden") is bool th ? th : !Json.Truthy(Get(t, "desc")),
                        "fromModule", false);
                    if (IsIntIn(Get(t, "potMin"), double.MinValue, double.MaxValue)) d["potMin"] = Get(t, "potMin");
                    if (Get(t, "potBelow") is Dictionary<string, object> pb) d["potBelow"] = new Dictionary<string, object>(pb);
                    outp.Add(d);
                }
                return outp;
            }

            List<object> TalentsOf(bool golden) => TalentList(
                golden && Get(sp, "talentsGolden") is List<object> tg ? tg : Get(sp, "talents"));

            var modules = new List<Dictionary<string, object>>();
            if (Get(sp, "modules") is List<object> modsIn)
            {
                for (int i = 0; i < modsIn.Count; i++)
                {
                    var m = modsIn[i];
                    var mid = Get(m, "id") is string mis ? JsTrim(mis) : "";
                    var typeNameRaw = Get(m, "type") is string mts && JsTrim(mts).Length > 0 ? JsTrim(mts)
                        : "WS-" + (i < 3 ? "XYZ"[i].ToString() : "Z");
                    var attr = new Dictionary<string, object>(StringComparer.Ordinal);
                    if (Get(m, "attr") is Dictionary<string, object> attrSrc)
                        foreach (var kv in attrSrc)
                            if (IsFin(kv.Value) && Num(kv.Value) != 0) attr[kv.Key] = kv.Value;
                    var traitBb = Get(m, "traitBb") is Dictionary<string, object> tb ? new Dictionary<string, object>(tb) : new Dictionary<string, object>(StringComparer.Ordinal);
                    var traitBbStr = Get(m, "traitBbStr") is Dictionary<string, object> tbs ? new Dictionary<string, object>(tbs) : new Dictionary<string, object>(StringComparer.Ordinal);
                    bool hasTrait = (Get(m, "traitDesc") is string mtd && JsTrim(mtd).Length > 0)
                        || (Get(m, "moduleDesc") is string mmd && JsTrim(mmd).Length > 0)
                        || traitBb.Count > 0 || traitBbStr.Count > 0 || IsPairGrid(Get(m, "rangeGrid"));
                    Dictionary<string, object> traitOverride = null;
                    if (hasTrait)
                    {
                        traitOverride = KitShared.M(
                            "desc", Get(m, "traitDesc") is string tdsc ? tdsc : "",
                            "descRaw", Get(m, "traitDescRaw") is string tdr && tdr.Length > 0 ? tdr
                                : (Get(m, "traitDesc") is string tdsc2 ? tdsc2 : ""),
                            "bb", new Dictionary<string, object>(traitBb),
                            "bbStr", new Dictionary<string, object>(traitBbStr),
                            "rangeGrid", IsPairGrid(Get(m, "rangeGrid")) ? CopyPairs(Get(m, "rangeGrid")) : null);
                        if (Get(m, "moduleDesc") is string mdesc && mdesc.Length > 0)
                        {
                            traitOverride["moduleDesc"] = mdesc;
                            traitOverride["moduleDescRaw"] = Get(m, "moduleDescRaw") is string mdr && mdr.Length > 0 ? mdr : mdesc;
                            if (mdesc.Contains("攻击范围扩大")) traitOverride["rangeExpand"] = true;
                            if (mdesc.Contains("集成战略")) traitOverride["modeOnly"] = true;
                        }
                    }
                    var talentChanges = new List<object>();
                    if (Get(m, "talentChanges") is List<object> tcs)
                    {
                        foreach (var ch in tcs)
                        {
                            var c = KitShared.M(
                                "talentIndex", IsIntIn(Get(ch, "talentIndex"), double.MinValue, double.MaxValue) ? Get(ch, "talentIndex") : -1.0,
                                "name", Get(ch, "name") is string cn && cn.Length > 0 ? cn : null,
                                "desc", Get(ch, "desc") is string cdsc && cdsc.Length > 0 ? cdsc : null,
                                "descRaw", Get(ch, "descRaw") is string cdr && cdr.Length > 0 ? cdr
                                    : (Get(ch, "desc") is string cdsc2 && cdsc2.Length > 0 ? cdsc2 : null),
                                "bb", Get(ch, "bb") is Dictionary<string, object> cbb ? new Dictionary<string, object>(cbb) : new Dictionary<string, object>(StringComparer.Ordinal),
                                "bbStr", new Dictionary<string, object>(StringComparer.Ordinal),
                                "rangeGrid", IsPairGrid(Get(ch, "rangeGrid")) ? CopyPairs(Get(ch, "rangeGrid")) : null,
                                "tokenKey", Get(ch, "tokenKey") is string ctk && ctk.Length > 0 ? ctk : null,
                                "hidden", !(Get(ch, "hidden") is bool chh && !chh));
                            if (IsFin(Get(ch, "skillIndex")) && IsIntIn(Get(ch, "skillIndex"), double.MinValue, double.MaxValue)) c["skillIndex"] = Get(ch, "skillIndex");
                            if (IsIntIn(Get(ch, "potMin"), double.MinValue, double.MaxValue)) c["potMin"] = Get(ch, "potMin");
                            if (Get(ch, "potBelow") is Dictionary<string, object> cpb) c["potBelow"] = new Dictionary<string, object>(cpb);
                            talentChanges.Add(c);
                        }
                    }
                    modules.Add(KitShared.M(
                        "uniEquipId", mid,
                        "name", Get(m, "name") is string mname && mname.Length > 0 ? mname : mid,
                        "typeName", typeNameRaw,
                        "typeIcon", Get(m, "typeIcon") is string mti && mti.Length > 0 ? mti : typeNameRaw.ToLowerInvariant(),
                        "icon", mid,
                        "isDefault", Get(m, "isDefault") is bool midf && midf,
                        "level", IsIntIn(Get(m, "level"), 1, 3) ? Get(m, "level") : (tier == 7 ? Tier7StatusValue("golden", "equipLevel") : 1.0),
                        "attr", attr,
                        "traitOverride", traitOverride,
                        "talentChanges", talentChanges));
                }
            }
            var defaultModule = modules.FirstOrDefault(m => Json.Get(m, "isDefault") is bool b && b);
            if (modules.Count > 0 && defaultModule == null)
                warnings.Add("模组列表里没有 isDefault: true 的那一个：精锐记录会按「不带模组」生成，玩家在载入界面仍能选这些模组。");

            Dictionary<string, object> ModulePointer(bool golden) => KitShared.M(
                "id", defaultModule != null ? defaultModule["uniEquipId"] : null,
                "name", defaultModule != null ? defaultModule["name"] : null,
                "type", defaultModule != null ? defaultModule["typeName"] : null,
                "level", defaultModule != null ? (golden ? defaultModule["level"] : 0.0) : 1.0,
                "active", golden && defaultModule != null);

            var traitBaseObj = KitShared.M(
                "desc", StrOr(Get(sp, "traitDesc"), ""),
                "descRaw", Get(sp, "traitDescRaw") is string tdr2 && tdr2.Length > 0 ? tdr2 : StrOr(Get(sp, "traitDesc"), ""),
                "bb", Get(sp, "traitBb") is Dictionary<string, object> tbb2 ? new Dictionary<string, object>(tbb2) : new Dictionary<string, object>(StringComparer.Ordinal),
                "bbStr", Get(sp, "traitBbStr") is Dictionary<string, object> tbs2 ? new Dictionary<string, object>(tbs2) : new Dictionary<string, object>(StringComparer.Ordinal),
                "rangeGrid", IsPairGrid(Get(sp, "traitRangeGrid")) ? CopyPairs(Get(sp, "traitRangeGrid")) : null);

            Dictionary<string, object> TraitFrom(object o, Dictionary<string, object> fallback)
            {
                var od = o as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
                return KitShared.M(
                    "desc", Get(od, "desc") is string ds ? ds : (string)fallback["desc"],
                    "descRaw", Get(od, "descRaw") is string dr && dr.Length > 0 ? dr
                        : (Get(od, "desc") is string ds2 ? ds2 : (string)fallback["descRaw"]),
                    "bb", Get(od, "bb") is Dictionary<string, object> bb ? new Dictionary<string, object>(bb)
                        : new Dictionary<string, object>((Dictionary<string, object>)fallback["bb"]),
                    "bbStr", Get(od, "bbStr") is Dictionary<string, object> bs ? new Dictionary<string, object>(bs)
                        : new Dictionary<string, object>((Dictionary<string, object>)fallback["bbStr"]),
                    "rangeGrid", IsPairGrid(Get(od, "rangeGrid")) ? CopyPairs(Get(od, "rangeGrid")) : fallback["rangeGrid"]);
            }

            var goldenTraitBase = IsPlainObj(Get(sp, "traitGolden"))
                ? TraitFrom(Get(sp, "traitGolden"), traitBaseObj)
                : new Dictionary<string, object>(traitBaseObj);
            var goldenTalentsBase = TalentsOf(true);
            if (Get(sp, "talentsGolden") is List<object> tg2
                && RecordDiff.Stringify(tg2) != RecordDiff.Stringify(Get(sp, "talents") ?? new List<object>()))
                warnings.Add("spec.talentsGolden 与 spec.talents 不同：精锐记录用的是精锐那一份（官方有 38 位干员两态天赋数值不同）");

            Dictionary<string, object> Commons()
            {
                var common = KitShared.M(
                    "tier", tier, "isHidden", false, "isDiy", false, "visible", true, "chessType", "NORMAL",
                    "directToHand", Get(sp, "directToHand") is bool dth && dth,
                    "name", nameVal,
                    "appellation", Get(sp, "appellation") is string ap && ap.Length > 0 ? ap : nameVal,
                    "charId", null, "profession", prof, "subProfessionId", sub,
                    "subProfessionName", Get(sp, "subProfessionName") is string spn && spn.Length > 0 ? spn : sub,
                    "position", position, "nationId", null,
                    "bonds", Get(sp, "bonds") is List<object> bl ? new List<object>(bl) : new List<object>(),
                    "garrisonIds", new List<object>(),
                    "price", IsFin(Get(sp, "price")) ? Get(sp, "price") : td["price"], "sellPrice", 1.0,
                    "immunities", KitShared.M("stun", false, "silence", false, "sleep", false, "frozen", false, "levitate", false),
                    "rangeId", null, "rangeGrid", rangeGrid,
                    "dmgType", cls["dmgType"], "attackKind", cls["attackKind"], "projectile", cls["projectile"],
                    "canHitFly", cls["canHitFly"], "targetPriority", null,
                    "trait", new Dictionary<string, object>(traitBaseObj),
                    "tokens", new List<object>(),
                    "assets", spine != null
                        ? KitShared.M("avatar", Get(sp, "assetsAvatar") is string aa && Json.Truthy(aa) ? aa : spine,
                            "portrait", Get(sp, "assetsAvatar") is string aa2 && Json.Truthy(aa2) ? aa2 : spine,
                            "spine", spine, "skillIcon", null, "subProfIcon", null)
                        : null,
                    "workshop", KitShared.M("schema", 1.0, "id", ids["slug"]));
                return common;
            }

            var goldenStatsBase = NormStats((Dictionary<string, object>)Get(statsIn, "golden"));
            var common = Commons();
            var baseRec = new Dictionary<string, object>(common, StringComparer.Ordinal)
            {
                ["chessId"] = ids["base"],
                ["baseId"] = ids["base"],
                ["goldenId"] = ids["golden"],
                ["isGolden"] = false,
                ["rarity"] = IsFin(Get(sp, "rarity")) ? Get(sp, "rarity") : td["rarity"],
                ["upgradeNum"] = 3.0,
                ["upgradeChessId"] = ids["golden"],
                ["status"] = StatusOf(false),
                ["stats"] = NormStats((Dictionary<string, object>)Get(statsIn, "normal")),
                ["skill"] = SkillRecord(false),
                ["skills"] = sk != null ? new List<object> { SkillRecord(false) } : new List<object>(),
                ["talents"] = TalentsOf(false),
                ["module"] = ModulePointer(false),
            };

            var goldenRec = new Dictionary<string, object>(common, StringComparer.Ordinal)
            {
                ["chessId"] = ids["golden"],
                ["baseId"] = ids["base"],
                ["goldenId"] = ids["golden"],
                ["isGolden"] = true,
                ["rarity"] = IsFin(Get(sp, "rarity")) ? Get(sp, "rarity") : td["rarity"],
                ["upgradeNum"] = 0.0,
                ["upgradeChessId"] = null,
                ["status"] = StatusOf(true),
            };
            if (IsPairGrid(Get(sp, "rangeGridGolden"))) goldenRec["rangeGrid"] = CopyPairs(Get(sp, "rangeGridGolden"));
            goldenRec["statsBase"] = goldenStatsBase;
            goldenRec["traitBase"] = goldenTraitBase;
            goldenRec["talentsBase"] = goldenTalentsBase;
            goldenRec["stats"] = defaultModule != null
                ? LoadoutRecord.ComposeStats(goldenStatsBase, (Dictionary<string, object>)defaultModule["attr"])
                : goldenStatsBase;
            goldenRec["trait"] = defaultModule != null && defaultModule["traitOverride"] != null
                ? new Dictionary<string, object>((Dictionary<string, object>)defaultModule["traitOverride"])
                : goldenTraitBase;
            goldenRec["talents"] = defaultModule != null
                ? ComposeTalentsWithPotential(goldenTalentsBase, (List<object>)defaultModule["talentChanges"])
                : goldenTalentsBase;
            if (Get(sp, "modules") is List<object>)
                goldenRec["modules"] = modules.Select(m => (object)new Dictionary<string, object>(m)).ToList();
            goldenRec["module"] = ModulePointer(true);
            goldenRec["skill"] = SkillRecord(true);
            goldenRec["skills"] = sk != null ? new List<object> { SkillRecord(true) } : new List<object>();

            return KitShared.M("ok", true, "base", baseRec, "golden", goldenRec, "warnings", warnings);
        }

        // ---- 记录 → spec ----

        public static Dictionary<string, object> SpecFromChessRecord(object baseObj, object goldenObj = null)
        {
            if (!IsPlainObj(baseObj)) return null;
            var baseRec = (Dictionary<string, object>)baseObj;
            var g = IsPlainObj(goldenObj) ? (Dictionary<string, object>)goldenObj : baseRec;
            double Num2(object v, double fallback) => IsFin(v) ? (double)v : fallback;

            Dictionary<string, object> StatsOf(Dictionary<string, object> rec)
            {
                var st = Get(rec, "stats") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
                var outd = KitShared.M(
                    "maxHp", Num2(Get(st, "maxHp"), 1400), "atk", Num2(Get(st, "atk"), 450), "def", Num2(Get(st, "def"), 140),
                    "res", Num2(Get(st, "res"), 0), "cost", Num2(Get(st, "cost"), 18), "blockCnt", Num2(Get(st, "blockCnt"), 1),
                    "bat", Num2(Get(st, "bat"), 1.2));
                foreach (var k in new[] { "aspd", "respawnTime", "spRecovery", "hpRecoveryPerSec", "moveSpeed", "tauntLevel", "massLevel" })
                    if (IsFin(Get(st, k))) outd[k] = Get(st, k);
                return outd;
            }

            List<object> Grid(object v) => IsPairGrid(v) ? CopyPairs(v) : null;

            Dictionary<string, object> SkillOf(object skObj)
            {
                if (!IsPlainObj(skObj)) return null;
                var skd = (Dictionary<string, object>)skObj;
                var outd = KitShared.M(
                    "name", Get(skd, "name") is string n ? n : "",
                    "desc", Get(skd, "desc") is string d ? d : "",
                    "skillType", Get(skd, "skillType") is string st ? st : "MANUAL",
                    "durationType", Get(skd, "durationType") is string dt ? dt : "NONE",
                    "duration", Num2(Get(skd, "duration"), 0),
                    "spType", Get(skd, "spType") is string spt ? spt : "INCREASE_WITH_TIME",
                    "spCost", Num2(Get(skd, "spCost"), 0), "initSp", Num2(Get(skd, "initSp"), 0),
                    "maxChargeTime", Num2(Get(skd, "maxChargeTime"), 1),
                    "triggerRule", Get(skd, "trigger") is Dictionary<string, object> trg && Get(trg, "rule") is string rule ? rule : "DEFAULT",
                    "bb", Get(skd, "bb") is Dictionary<string, object> bb ? new Dictionary<string, object>(bb) : new Dictionary<string, object>(StringComparer.Ordinal));
                var rg = Grid(Get(skd, "rangeGrid"));
                if (rg != null) outd["rangeGrid"] = rg;
                return outd;
            }

            List<object> SlimTalents(object listObj)
            {
                var list = listObj as List<object> ?? new List<object>();
                var outp = new List<object>();
                for (int i = 0; i < list.Count; i++)
                {
                    var t = list[i];
                    var outd = KitShared.M(
                        "name", Json.Truthy(Get(t, "name")) ? Get(t, "name") : "",
                        "desc", Json.Truthy(Get(t, "desc")) ? Get(t, "desc") : "",
                        "bb", Get(t, "bb") is Dictionary<string, object> bb ? new Dictionary<string, object>(bb) : new Dictionary<string, object>(StringComparer.Ordinal));
                    if (IsIntIn(Get(t, "index"), double.MinValue, double.MaxValue) && Num(Get(t, "index")) != i) outd["index"] = Get(t, "index");
                    if (Get(t, "descRaw") is string dr && dr.Length > 0 && !Equals(dr, Get(t, "desc"))) outd["descRaw"] = dr;
                    if (Get(t, "bbStr") is Dictionary<string, object> bs && bs.Count > 0) outd["bbStr"] = new Dictionary<string, object>(bs);
                    if (IsPairGrid(Get(t, "rangeGrid"))) outd["rangeGrid"] = CopyPairs(Get(t, "rangeGrid"));
                    if (Get(t, "tokenKey") is string tk && tk.Length > 0) outd["tokenKey"] = tk;
                    if (Get(t, "hidden") is bool h) outd["hidden"] = h;
                    if (IsIntIn(Get(t, "potMin"), double.MinValue, double.MaxValue)) outd["potMin"] = Get(t, "potMin");
                    if (Get(t, "potBelow") is Dictionary<string, object> pb) outd["potBelow"] = new Dictionary<string, object>(pb);
                    outp.Add(outd);
                }
                return outp;
            }

            var spec = KitShared.M(
                "id", "",
                "name", Get(baseRec, "name") is string nm ? nm : "",
                "appellation", Get(baseRec, "appellation") is string ap ? ap : "",
                "tier", Get(baseRec, "tier"), "profession", Get(baseRec, "profession"));
            if (Get(baseRec, "directToHand") is bool dth && dth) spec["directToHand"] = true;
            spec["subProfessionId"] = Get(baseRec, "subProfessionId") is string spi ? spi : "";
            spec["subProfessionName"] = Get(baseRec, "subProfessionName") is string spn ? spn : "";
            spec["position"] = Get(baseRec, "position");
            var trait = Get(baseRec, "trait");
            spec["traitDesc"] = Get(trait, "desc") is string tdesc ? tdesc : "";
            if (Get(trait, "descRaw") is string tdr && tdr.Length > 0 && !Equals(tdr, Get(trait, "desc"))) spec["traitDescRaw"] = tdr;
            if (Get(trait, "bb") is Dictionary<string, object> tbb && tbb.Count > 0) spec["traitBb"] = new Dictionary<string, object>(tbb);
            if (Get(trait, "bbStr") is Dictionary<string, object> tbs && tbs.Count > 0) spec["traitBbStr"] = new Dictionary<string, object>(tbs);
            if (IsPairGrid(Get(trait, "rangeGrid"))) spec["traitRangeGrid"] = CopyPairs(Get(trait, "rangeGrid"));
            spec["assetsSpine"] = Get(baseRec, "assets") is Dictionary<string, object> assets && Get(assets, "spine") is string spine ? spine : "";
            spec["stats"] = KitShared.M(
                "normal", StatsOf(baseRec),
                "golden", StatsOf(Get(g, "statsBase") is Dictionary<string, object> sb
                    ? new Dictionary<string, object>(g, StringComparer.Ordinal) { ["stats"] = sb } : g));
            spec["talents"] = SlimTalents(Get(baseRec, "talents"));

            var talentsBase = Get(g, "talentsBase") is List<object> tbl ? tbl : null;
            if (Get(g, "traitBase") is Dictionary<string, object> trb
                && RecordDiff.Stringify(trb) != RecordDiff.Stringify(Get(baseRec, "trait") ?? null))
            {
                var tg = KitShared.M("desc", Get(trb, "desc") is string d ? d : "");
                if (Get(trb, "descRaw") is string dr2 && dr2.Length > 0 && !Equals(dr2, Get(trb, "desc"))) tg["descRaw"] = dr2;
                if (Get(trb, "bb") is Dictionary<string, object> bb2 && bb2.Count > 0) tg["bb"] = new Dictionary<string, object>(bb2);
                if (Get(trb, "bbStr") is Dictionary<string, object> bs2 && bs2.Count > 0) tg["bbStr"] = new Dictionary<string, object>(bs2);
                if (IsPairGrid(Get(trb, "rangeGrid"))) tg["rangeGrid"] = CopyPairs(Get(trb, "rangeGrid"));
                spec["traitGolden"] = tg;
            }
            if (talentsBase != null)
            {
                var slim = SlimTalents(talentsBase);
                if (RecordDiff.Stringify(slim) != RecordDiff.Stringify(spec["talents"])) spec["talentsGolden"] = slim;
            }
            var rgBase = Grid(Get(baseRec, "rangeGrid"));
            if (rgBase != null) spec["rangeGrid"] = rgBase;
            if (IsPairGrid(Get(g, "rangeGrid"))
                && RecordDiff.Stringify(Get(g, "rangeGrid")) != RecordDiff.Stringify(Get(baseRec, "rangeGrid")))
                spec["rangeGridGolden"] = CopyPairs(Get(g, "rangeGrid"));
            var skill = SkillOf(Get(baseRec, "skill"));
            if (skill != null) spec["skill"] = skill;
            if (Get(baseRec, "bonds") is List<object> bonds && bonds.Count > 0) spec["bonds"] = new List<object>(bonds);
            if (IsFin(Get(baseRec, "price"))) spec["price"] = Get(baseRec, "price");
            if (IsFin(Get(baseRec, "rarity"))) spec["rarity"] = Get(baseRec, "rarity");

            var derived = Classify(KitShared.M(
                "profession", Get(baseRec, "profession"), "subProfessionId", Get(baseRec, "subProfessionId"),
                "position", Get(baseRec, "position"),
                "traitDesc", Get(trait, "desc") is string td3 ? td3 : ""));
            foreach (var k in new[] { "dmgType", "attackKind", "projectile" })
                if (Get(baseRec, k) is string sv && sv.Length > 0 && !Equals(sv, derived[k]))
                    spec[k] = sv;
            if (Get(baseRec, "canHitFly") is bool cf && cf != (bool)derived["canHitFly"]) spec["canHitFly"] = cf;

            var mods = Get(g, "modules") is List<object> gm ? gm
                : (Get(baseRec, "modules") is List<object> bm ? bm : null);
            if (mods != null && mods.Count == 0) spec["modules"] = new List<object>();
            if (mods != null && mods.Count > 0)
            {
                var list = new List<object>();
                foreach (var mObj in mods)
                {
                    if (!IsPlainObj(mObj)) continue;
                    var m = (Dictionary<string, object>)mObj;
                    var outd = KitShared.M(
                        "id", Get(m, "uniEquipId") is string ue ? ue : "",
                        "name", Get(m, "name") is string mn ? mn : "",
                        "type", Get(m, "typeName") is string mt ? mt : "");
                    if (Get(m, "typeIcon") is string ti && ti.Length > 0 && ti != StrOr(Get(m, "typeName"), "").ToLowerInvariant())
                        outd["typeIcon"] = ti;
                    outd["isDefault"] = Get(m, "isDefault") is bool idf && idf;
                    outd["level"] = IsIntIn(Get(m, "level"), 1, 3) ? Get(m, "level") : 1.0;
                    outd["attr"] = Get(m, "attr") is Dictionary<string, object> at ? new Dictionary<string, object>(at) : new Dictionary<string, object>(StringComparer.Ordinal);
                    if (Get(m, "traitOverride") is Dictionary<string, object> to)
                    {
                        if (Get(to, "desc") is string tdo) outd["traitDesc"] = tdo;
                        if (Get(to, "descRaw") is string tor && tor.Length > 0 && !Equals(tor, Get(to, "desc"))) outd["traitDescRaw"] = tor;
                        if (Get(to, "bb") is Dictionary<string, object> tob) outd["traitBb"] = new Dictionary<string, object>(tob);
                        if (Get(to, "moduleDesc") is string tomd && tomd.Length > 0) outd["moduleDesc"] = tomd;
                        if (Get(to, "moduleDescRaw") is string tomr && tomr.Length > 0 && !Equals(tomr, Get(to, "moduleDesc"))) outd["moduleDescRaw"] = tomr;
                        if (Get(to, "bbStr") is Dictionary<string, object> tobs && tobs.Count > 0) outd["traitBbStr"] = new Dictionary<string, object>(tobs);
                        var mg = Grid(Get(to, "rangeGrid"));
                        if (mg != null) outd["rangeGrid"] = mg;
                    }
                    if (Get(m, "talentChanges") is List<object> tcs && tcs.Count > 0)
                    {
                        var changes = new List<object>();
                        foreach (var chObj in tcs)
                        {
                            if (!IsPlainObj(chObj)) continue;
                            var ch = (Dictionary<string, object>)chObj;
                            var c = KitShared.M(
                                "talentIndex", IsIntIn(Get(ch, "talentIndex"), double.MinValue, double.MaxValue) ? Get(ch, "talentIndex") : -1.0,
                                "name", Get(ch, "name") is string cn ? cn : null,
                                "desc", Get(ch, "desc") is string cd ? cd : null,
                                "bb", Get(ch, "bb") is Dictionary<string, object> cbb ? new Dictionary<string, object>(cbb) : new Dictionary<string, object>(StringComparer.Ordinal));
                            if (Get(ch, "descRaw") is string cdr && cdr.Length > 0 && !Equals(cdr, Get(ch, "desc"))) c["descRaw"] = cdr;
                            if (Get(ch, "bbStr") is Dictionary<string, object> cbs && cbs.Count > 0) c["bbStr"] = new Dictionary<string, object>(cbs);
                            if (Get(ch, "tokenKey") is string ctk && ctk.Length > 0) c["tokenKey"] = ctk;
                            if (Get(ch, "hidden") is bool chh && !chh) c["hidden"] = false;
                            if (IsIntIn(Get(ch, "potMin"), double.MinValue, double.MaxValue)) c["potMin"] = Get(ch, "potMin");
                            if (Get(ch, "potBelow") is Dictionary<string, object> cpb) c["potBelow"] = new Dictionary<string, object>(cpb);
                            var cg = Grid(Get(ch, "rangeGrid"));
                            if (cg != null) c["rangeGrid"] = cg;
                            changes.Add(c);
                        }
                        outd["talentChanges"] = changes;
                    }
                    list.Add(outd);
                }
                spec["modules"] = list;
            }
            return spec;
        }

        // ---- 校验 ----

        public static List<object> ValidateChessRecord(object rec, Dictionary<string, object> opts = null)
        {
            var outp = new List<object>();
            void Err(string field, string code, string message, string hint = null)
            {
                var d = KitShared.M("field", field, "code", code, "message", message, "severity", "error");
                if (!string.IsNullOrEmpty(hint)) d["hint"] = hint;
                outp.Add(d);
            }
            void Warn(string field, string code, string message, string hint = null)
            {
                var d = KitShared.M("field", field, "code", code, "message", message, "severity", "warning");
                if (!string.IsNullOrEmpty(hint)) d["hint"] = hint;
                outp.Add(d);
            }

            if (!IsPlainObj(rec))
            {
                Err("", "NOT_AN_OBJECT", "record must be a JSON object");
                return outp;
            }
            var r = (Dictionary<string, object>)rec;
            var op = opts ?? new Dictionary<string, object>(StringComparer.Ordinal);
            object idObj = op.TryGetValue("id", out var idv) && idv != null ? idv : Get(r, "chessId");
            if (!(idObj is string id) || !ID_RE.IsMatch(id))
                Err("chessId", "BAD_ID", "\"" + JsStr(idObj) + "\" is not a usable id");
            if (r.ContainsKey("chessId") && !Equals(Json.Get(r, "chessId"), idObj))
                Err("chessId", "ID_MISMATCH", "chessId \"" + JsStr(Json.Get(r, "chessId")) + "\" does not equal its key \"" + JsStr(idObj) + "\"");
            var official = new HashSet<string>(StringComparer.Ordinal);
            if (op.TryGetValue("officialIds", out var oid))
            {
                if (oid is HashSet<string> hs) foreach (var x in hs) official.Add(x);
                else if (oid is List<object> ol) foreach (var x in ol) if (x is string xs) official.Add(xs);
            }
            if (idObj is string istr && official.Contains(istr))
                Err("chessId", "OFFICIAL_ID_COLLISION", "\"" + istr + "\" already exists in the official data",
                    "replace it only on purpose: add \"chess:" + istr + "\" to the pack's overrides");

            bool isGolden = Json.Get(r, "isGolden") is bool ig && ig
                || (idObj is string ids2 && ids2.EndsWith("_b", StringComparison.Ordinal));
            if (isGolden && !(Json.Get(r, "isGolden") is bool ig2 && ig2))
                Warn("isGolden", "IMPLIED", "isGolden is implied by the _b suffix but not set");
            if (!isGolden && Json.Get(r, "isGolden") is bool ig3 && ig3)
                Err("isGolden", "CONFLICT", "isGolden is true but the id does not end in _b");
            if (!IsIntIn(Get(r, "tier"), 1, 7)) Err("tier", "BAD_TIER", "tier must be an integer 1..7");
            if (Num(Get(r, "tier")) == 7)
                Warn("tier", "TIER7_RECON_ONLY", "tier 7 chess is only drawable in recon mode (its shop tops out at 7; official modes stop at tier 6)");
            if (!(IsIntIn(Get(r, "rarity"), double.MinValue, double.MaxValue) && Num(Get(r, "rarity")) >= 1 && Num(Get(r, "rarity")) <= 6))
                Warn("rarity", "BAD_RARITY", "rarity should be an integer 1..6");
            if (!PROFESSIONS.Contains(StrOr(Get(r, "profession"), "").ToUpperInvariant()))
                Err("profession", "BAD_PROFESSION", "profession must be one of " + string.Join(", ", PROFESSIONS));
            if (!new[] { "MELEE", "RANGED" }.Contains(StrOr(Get(r, "position"), "").ToUpperInvariant()))
                Err("position", "BAD_POSITION", "position must be MELEE or RANGED");
            if (!IsPairGrid(Get(r, "rangeGrid")))
                Err("rangeGrid", "BAD_RANGE", "rangeGrid must be a non-empty array of [dRow, dCol] integer pairs");
            if (Json.Get(r, "visible") is bool vis && !vis)
                Warn("visible", "NOT_VISIBLE", "visible is false: the operator never enters the shop pool");
            if (!DMG_TYPES.Contains(StrOr(Get(r, "dmgType"), "")))
                Err("dmgType", "BAD_ENUM", "dmgType must be one of " + string.Join(", ", DMG_TYPES));
            if (!ATTACK_KINDS.Contains(StrOr(Get(r, "attackKind"), "")))
                Err("attackKind", "BAD_ENUM", "attackKind must be one of " + string.Join(", ", ATTACK_KINDS));
            if (Get(r, "projectile") != null && !PROJECTILES.Contains(StrOr(Get(r, "projectile"), "")))
                Err("projectile", "BAD_ENUM", "projectile must be one of " + string.Join(", ", PROJECTILES));
            if (!(Json.Get(r, "canHitFly") is bool))
                Warn("canHitFly", "MISSING", "canHitFly is not a boolean: the engine treats it as falsy");

            var clsDerived = Classify(KitShared.M(
                "profession", Get(r, "profession"), "subProfessionId", Get(r, "subProfessionId"),
                "position", Get(r, "position"),
                "traitDesc", Get(r, "trait") is Dictionary<string, object> rt ? Get(rt, "desc") : null));
            var overridden = new List<string>();
            foreach (var k in new[] { "dmgType", "attackKind", "projectile" })
                if (Get(r, k) is string sv && !Equals(sv, clsDerived[k])) overridden.Add(k);
            if (Json.Get(r, "canHitFly") is bool chf && chf != (bool)clsDerived["canHitFly"]) overridden.Add("canHitFly");
            if (overridden.Count > 0)
                Warn("dmgType", "CLASS_OVERRIDE",
                    "this operator overrides the derived attack class (" + string.Join(", ", overridden) + "): 职业与分支推导的是 "
                    + JsStr(clsDerived["dmgType"]) + "/" + JsStr(clsDerived["attackKind"]) + "，记录里写的是 "
                    + JsStr(Get(r, "dmgType")) + "/" + JsStr(Get(r, "attackKind")));

            if (r.ContainsKey("modules"))
            {
                var mods = Json.Get(r, "modules");
                if (!(mods is List<object> modList))
                {
                    Err("modules", "BAD_MODULES", "modules must be an array of module records");
                }
                else if (!isGolden && modList.Count > 0)
                {
                    Warn("modules", "MODULES_ON_NORMAL", "modules are only read on the elite (_b) record: the normal record's modules are ignored");
                }
                else
                {
                    var seen = new HashSet<string>(StringComparer.Ordinal);
                    int defaults = 0;
                    for (int i = 0; i < modList.Count; i++)
                    {
                        var at = "modules[" + i + "]";
                        if (!(modList[i] is Dictionary<string, object> m))
                        {
                            Err(at, "BAD_MODULE", "a module must be an object");
                            continue;
                        }
                        var uid = Json.Get(m, "uniEquipId");
                        if (!(uid is string us) || !ID_RE.IsMatch(us)) Err(at + ".uniEquipId", "BAD_ID", "uniEquipId must be a usable id");
                        else if (!seen.Add(us)) Err(at + ".uniEquipId", "DUPLICATE", "\"" + us + "\" is listed twice");
                        if (!(Json.Get(m, "name") is string mname) || mname.Length == 0)
                            Warn(at + ".name", "MISSING", "a module without a name shows its id in the loadout screen");
                        if (Json.Get(m, "isDefault") is bool md && md) defaults++;
                        if (m.ContainsKey("level") && !IsIntIn(Json.Get(m, "level"), 1, 3))
                            Warn(at + ".level", "BAD_LEVEL", "module level should be 1..3 (officially 1 or 3)");
                        if (m.ContainsKey("attr"))
                        {
                            if (!(Json.Get(m, "attr") is Dictionary<string, object> ma))
                                Err(at + ".attr", "BAD_ATTR", "attr must be an object of flat stat bonuses");
                            else foreach (var kv in ma)
                                if (!IsFin(kv.Value)) Err(at + ".attr." + kv.Key, "BAD_NUMBER", "attr[\"" + kv.Key + "\"] must be a number");
                        }
                        var to = Json.Get(m, "traitOverride");
                        if (to != null)
                        {
                            if (!(to is Dictionary<string, object> tod))
                                Err(at + ".traitOverride", "BAD_OVERRIDE", "traitOverride must be an object");
                            else if (Json.Get(tod, "bb") is Dictionary<string, object> tobb)
                                foreach (var key in tobb.Keys)
                                    if (BbKeyProblem(key) == "unknown")
                                        Warn(at + ".traitOverride.bb[\"" + key + "\"]", "BB_UNKNOWN_KEY", "\"" + key + "\" is not read by the generic kit");
                        }
                        if (Json.Get(m, "talentChanges") is List<object> tcs)
                            for (int ci = 0; ci < tcs.Count; ci++)
                            {
                                if (!(tcs[ci] is Dictionary<string, object> ch))
                                {
                                    Err(at + ".talentChanges[" + ci + "]", "BAD_TALENT_CHANGE", "a talent change must be an object");
                                    continue;
                                }
                                if (!IsIntIn(Json.Get(ch, "talentIndex"), double.MinValue, double.MaxValue))
                                    Err(at + ".talentChanges[" + ci + "].talentIndex", "BAD_INDEX", "talentIndex must be an integer (-1 = a hidden module talent)");
                            }
                    }
                    if (defaults > 1) Err("modules", "MULTIPLE_DEFAULTS", defaults + " modules are marked isDefault: the loadout screen has exactly one default");
                    if (modList.Count > 0 && defaults == 0)
                        Warn("modules", "NO_DEFAULT", "no module is marked isDefault: the elite record is generated without a module (players can still pick one)");
                }
            }

            var st = Json.Get(r, "stats") as Dictionary<string, object>;
            if (st == null) Err("stats", "MISSING", "stats is required");
            else
            {
                if (!(IsFin(Json.Get(st, "maxHp")) && Num(Json.Get(st, "maxHp")) > 0))
                    Err("stats.maxHp", "BAD_NUMBER", "maxHp must be a positive number");
                foreach (var k in new[] { "atk", "def" })
                    if (!(IsFin(Json.Get(st, k)) && Num(Json.Get(st, k)) >= 0))
                        Err("stats." + k, "BAD_NUMBER", k + " must be a number >= 0");
                if (!(IsFin(Json.Get(st, "res")) && Num(Json.Get(st, "res")) >= 0 && Num(Json.Get(st, "res")) <= 100))
                    Err("stats.res", "BAD_NUMBER", "res must be 0..100");
                if (!(IsFin(Json.Get(st, "bat")) && Num(Json.Get(st, "bat")) > 0))
                    Err("stats.bat", "BAD_NUMBER", "bat must be > 0");
                if (!(IsFin(Json.Get(st, "cost")) && Num(Json.Get(st, "cost")) >= 0))
                    Err("stats.cost", "BAD_NUMBER", "cost must be a number >= 0");
            }

            var skRaw = r.ContainsKey("skill") ? Json.Get(r, "skill") : null;
            if (skRaw != null)
            {
                if (!(skRaw is Dictionary<string, object> sk))
                {
                    Err("skill", "BAD_SKILL", "skill must be an object or null");
                }
                else
                {
                    if (!SKILL_TYPES.Contains(StrOr(Json.Get(sk, "skillType"), "").ToUpperInvariant()))
                        Err("skill.skillType", "BAD_ENUM", "skillType must be one of " + string.Join(", ", SKILL_TYPES));
                    object triggerRule = Json.Get(sk, "trigger") is Dictionary<string, object> trg && Json.Get(trg, "rule") is string rule
                        ? rule : (sk.ContainsKey("triggerRule") ? Json.Get(sk, "triggerRule") : Undefined);
                    if (!ReferenceEquals(triggerRule, Undefined)
                        && !TRIGGER_RULES.Contains(JsStr(triggerRule).ToUpperInvariant())
                        && !KNOWN_CUSTOM_TRIGGER_RULES.Contains(JsStr(triggerRule).ToUpperInvariant()))
                        Warn("skill.triggerRule", "TRIGGER_CUSTOM", "\"" + JsStr(triggerRule) + "\" is not one of the engine's trigger rules ("
                            + string.Join(", ", TRIGGER_RULES) + "): 它不会自动释放，除非有手写 kit 自己 activate");
                    if (sk.ContainsKey("durationType") && !DURATION_TYPES.Contains(StrOr(Json.Get(sk, "durationType"), "").ToUpperInvariant()))
                        Err("skill.durationType", "BAD_ENUM", "durationType must be one of " + string.Join(", ", DURATION_TYPES));
                    if (!SP_TYPES.Contains(StrOr(Json.Get(sk, "spType"), "").ToUpperInvariant()))
                        Err("skill.spType", "BAD_ENUM", "spType must be one of " + string.Join(", ", SP_TYPES));
                    if (!(IsFin(Json.Get(sk, "spCost")) && Num(Json.Get(sk, "spCost")) >= 0))
                        Err("skill.spCost", "BAD_NUMBER", "spCost must be a number >= 0");
                    if (!(IsFin(Json.Get(sk, "initSp")) && Num(Json.Get(sk, "initSp")) >= 0))
                        Err("skill.initSp", "BAD_NUMBER", "initSp must be a number >= 0");
                    if (IsFin(Json.Get(sk, "spCost")) && IsFin(Json.Get(sk, "initSp")) && Num(Json.Get(sk, "initSp")) > Num(Json.Get(sk, "spCost")))
                        Warn("skill.initSp", "INIT_OVER_COST", "initSp is above spCost: the skill is ready at deployment");
                    if (IsFin(Json.Get(sk, "duration")) && Num(Json.Get(sk, "duration")) < -1)
                        Err("skill.duration", "BAD_NUMBER", "duration must be >= -1 (0 = instant, -1 = endless/ammo)");
                    if (StrOr(Json.Get(sk, "skillType"), "").ToUpperInvariant() == "MANUAL"
                        && (!IsFin(Json.Get(sk, "spCost")) || Num(Json.Get(sk, "spCost")) <= 0))
                        Warn("skill.spCost", "MANUAL_NO_COST", "a MANUAL skill with spCost 0 fires immediately and forever");
                    if (Json.Get(sk, "bb") is Dictionary<string, object> skbb)
                    {
                        var bases = new HashSet<string>(skbb.Keys.Select(BbKeyBase), StringComparer.Ordinal);
                        foreach (var key in skbb.Keys)
                        {
                            var problem = BbKeyProblem(key);
                            if (problem == "unknown")
                                Warn("skill.bb[\"" + key + "\"]", "BB_UNKNOWN_KEY", "\"" + key + "\" is not read by the generic kit, so it does nothing without a hand-written kits/<chessId>.js");
                            else if (problem == "attack-only")
                                Warn("skill.bb[\"" + key + "\"]", "BB_SPELLING", "generic.js reads this key only as \"attack@" + key + "\", so the plain spelling does nothing");
                            else if (problem == "plain-only")
                                Warn("skill.bb[\"" + key + "\"]", "BB_SPELLING", "generic.js reads this key only in its plain form, so an attack@/skill@ prefix does nothing");
                        }
                        if (Json.Get(sk, "durationType") is string dts && dts == "AMMO"
                            && !bases.Contains("trigger_time") && !bases.Contains("ammo") && !bases.Contains("cnt"))
                            Warn("skill.bb", "AMMO_NO_COUNT", "durationType AMMO needs an ammo count: bb.trigger_time, bb.ammo or bb.cnt");
                    }
                    else if ((Json.Get(sk, "durationType") is string dts2 && dts2 == "AMMO")
                             || (IsFin(Json.Get(sk, "duration")) && Num(Json.Get(sk, "duration")) != 0))
                        Warn("skill.bb", "EMPTY_BB", "the skill has a duration/ammo but no blackboard, so it changes no numbers");
                }
            }
            else if (Json.Get(r, "skills") is List<object> skills && skills.Count > 0)
            {
                Err("skill", "SKILL_MISMATCH", "skills[] is filled but skill is null — the engine fights with `skill`");
            }

            if (!(Json.Get(r, "talents") is List<object>)) Err("talents", "BAD_TALENTS", "talents must be an array (use [] for none)");
            if (!(Json.Get(r, "bonds") is List<object>)) Err("bonds", "BAD_BONDS", "bonds must be an array (use [] for none)");
            if (!IsPlainObj(Json.Get(r, "immunities")))
                Warn("immunities", "MISSING", "immunities is missing: the engine treats every immunity as false");
            if (!IsPlainObj(Json.Get(r, "assets")))
                Warn("assets", "MISSING", "assets is missing: the operator renders with the fallback look");
            if (!isGolden && Json.Truthy(Json.Get(r, "goldenId")) && !Equals(Json.Get(r, "baseId"), idObj))
                Warn("baseId", "BAD_BASE", "baseId should equal the record id \"" + JsStr(idObj) + "\"");
            if (isGolden && Json.Get(r, "baseId") is string bid2 && !bid2.EndsWith("_a", StringComparison.Ordinal))
                Warn("baseId", "BAD_BASE", "an elite record's baseId should end in _a");
            return outp;
        }

        public static List<object> AuthoringErrors(object issues)
        {
            if (!(issues is List<object> list)) return new List<object>();
            return list.Where(i => i is Dictionary<string, object> d && Json.Get(d, "severity") is string s && s == "error").ToList();
        }

        /// <summary>一行一条的问题文本（CLI / 编辑器面板用）。</summary>
        public static string FormatIssues(object issues)
        {
            if (!(issues is List<object> list) || list.Count == 0) return "no issues";
            var lines = new List<string>();
            foreach (var it in list)
            {
                var d = it as Dictionary<string, object>;
                string sev = d != null && Json.Get(d, "severity") is string s && s == "error" ? "ERROR" : "WARN ";
                string field = d != null && d.TryGetValue("field", out var fv) && Json.Truthy(fv) ? DataUtils.JsString(fv) : "(record)";
                string code = d != null && d.TryGetValue("code", out var cv) ? JsStr(cv) : "undefined";
                string message = d != null && d.TryGetValue("message", out var mv) ? JsStr(mv) : "undefined";
                string hint = d != null && d.TryGetValue("hint", out var hv) && Json.Truthy(hv) ? JsStr(hv) : "";
                lines.Add(sev + " " + field + " [" + code + "] " + message + (hint.Length > 0 ? " — " + hint : ""));
            }
            return string.Join("\n", lines);
        }
    }
}
