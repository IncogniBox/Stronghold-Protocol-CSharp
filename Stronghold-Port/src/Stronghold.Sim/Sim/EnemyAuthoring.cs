// Stronghold.Sim / EnemyAuthoring.cs
//
// 逐行移植自原工程 shared/enemyAuthoring.js：工坊 **ENEMY** 的作者层 —— 词表、三个推导量（attrPower / be / beFactor）、
// key 推导、派生整条 enemies.json 记录、反推可编辑 spec、校验与一行读数。
//
// attrPower 按客户端的 **float32** 语义算（Math.fround），be 用 Math.round（半值向 +∞）；两者都直接决定
// server/match/waves.js 的按阵营替换数量，所以必须复算而不是照抄。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class EnemyAuthoring
    {
        public static readonly List<string> ENEMY_RANKS = new List<string> { "NORMAL", "ELITE", "BOSS" };
        public static readonly List<string> ENEMY_MOTIONS = new List<string> { "WALK", "FLY" };
        public static readonly List<string> ENEMY_DMG_TYPES = new List<string> { "phys", "arts", "none" };
        public static readonly List<string> ENEMY_APPLY_WAYS = new List<string> { "MELEE", "RANGED", "NONE", "ALL" };
        public static readonly List<string> ENEMY_AC_TYPES = new List<string>
        {
            "SPECIAL", "ELEMENT", "INVISIBLE", "FLY", "REFLECTION", "DOT", "TIMES",
        };
        public static readonly List<string> ENEMY_IMMUNITIES = new List<string>
        {
            "stun", "silence", "sleep", "frozen", "levitate",
        };

        /// <summary>数值字段与缺省值（对应 build-data 的 mv(x, default)）。</summary>
        public static readonly Dictionary<string, object> ENEMY_STAT_DEFAULTS = KitShared.M(
            "maxHp", 1000.0, "atk", 0.0, "def", 0.0, "res", 0.0, "moveSpeed", 1.0, "bat", 1.0, "aspd", 100.0,
            "rangeRadius", 0.0, "blockCnt", 1.0, "massLevel", 0.0, "lpr", 1.0, "hpRecoveryPerSec", 0.0,
            "elementRes", 0.0, "elementDmgRes", 0.0, "hitRatePhys", 0.0, "hitRateArts", 0.0, "tauntLevel", 0.0);

        /// <summary>战力权重（constData 的四个 factor）。</summary>
        public static readonly Dictionary<string, object> POWER_FACTORS = KitShared.M(
            "maxHp", 1.0, "atk", 5.0, "def", 3.0, "res", 3.0);

        static readonly Regex SLUG_BAD = new Regex("[^a-z0-9_]+", RegexOptions.CultureInvariant);
        static readonly Regex ID_RE = new Regex("^[A-Za-z0-9_\\-.:]{1,64}$", RegexOptions.CultureInvariant);

        // ---- 小工具 ----

        static bool IsPlain(object v) => DataUtils.IsPlain(v);
        static bool IsFin(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d);
        static double Fin(object v, double dflt) => IsFin(v) ? (double)v : dflt;
        static double Fround(double x) => (double)(float)x;
        static double JsRound(double v) => Math.Floor(v + 0.5);

        static object Get(object o, string k) => o is Dictionary<string, object> d ? Json.Get(d, k) : null;

        /// <summary>JS 的 String(v)（null → "null"；undefined 由调用方处理）。</summary>
        static string JsText(object v) => v == null ? "null" : DataUtils.JsString(v);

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

        static Dictionary<string, object> Spread(object v)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            if (v is Dictionary<string, object> src)
                foreach (var kv in src) d[kv.Key] = kv.Value;
            else if (v is string s)
                for (int i = 0; i < s.Length; i++) d[i.ToString()] = s[i].ToString();
            return d;
        }

        // ---- 推导量 ----

        /// <summary>官方属性战力，按 float32 算（tools/build-data.mjs:1672-1686）。</summary>
        public static double AttrPowerOf(object stats)
        {
            var s = stats as Dictionary<string, object>;
            double atk = Fin(Get(s, "atk"), 0), maxHp = Fin(Get(s, "maxHp"), 0), def = Fin(Get(s, "def"), 0), res = Fin(Get(s, "res"), 0);
            double p = Fround(Fround(Fround(atk * 5.0) + Fround(maxHp * 1.0)) + Fround(def * 3.0));
            return Fround(p + Fround(3.0 * res));
        }

        /// <summary>战斗效能（tools/build-data.mjs:1881）；beFactor ≤ 0 时为 null。</summary>
        public static object BattleEffectivenessOf(object stats, object beFactor = null)
        {
            var s = stats as Dictionary<string, object>;
            double factor = IsFin(beFactor) ? (double)beFactor : 1.0;
            if (!(factor > 0)) return null;
            double sum = Fin(Get(s, "maxHp"), 0) * 1.0 + Fin(Get(s, "atk"), 0) * 5.0
                + Fin(Get(s, "def"), 0) * 3.0 + Fin(Get(s, "res"), 0) * 3.0;
            return JsRound(sum / factor);
        }

        /// <summary>`enemy_ws_<slug>` from a slug or id。</summary>
        public static Dictionary<string, object> EnemyKey(object idOrSlug)
        {
            string raw = Json.Truthy(idOrSlug) ? DataUtils.JsString(idOrSlug) : "";
            raw = JsTrim(raw).ToLowerInvariant();
            raw = SLUG_BAD.Replace(raw, "_").Trim('_');
            const string Prefix = "enemy_ws_";
            var slug = raw.StartsWith(Prefix, StringComparison.Ordinal) ? raw.Substring(Prefix.Length) : raw;
            return slug.Length > 0 ? KitShared.M("slug", slug, "key", Prefix + slug) : null;
        }

        /// <summary>覆盖模式的 key：原样保留官方 key（不加 enemy_ws_ 前缀）。</summary>
        public static Dictionary<string, object> OverrideEnemyKey(object rec)
        {
            if (!(rec is Dictionary<string, object> r)) return null;
            var key = Json.Get(r, "key") is string ks && ks.Length > 0 ? ks : null;
            return key != null ? KitShared.M("slug", key, "key", key) : null;
        }

        // ---- 派生整条记录 ----

        /// <summary>从作者知道的字段派生一条完整的 enemies.json 记录。</summary>
        public static Dictionary<string, object> DeriveEnemy(object spec, object overrideIds = null)
        {
            var errors = new List<object>();
            var warnings = new List<object>();
            void Req(bool cond, string field, string code, string message, string hint = null)
            {
                if (cond) return;
                var d = KitShared.M("field", field, "code", code, "message", message);
                if (!string.IsNullOrEmpty(hint)) d["hint"] = hint;
                errors.Add(d);
            }

            if (!(spec is Dictionary<string, object> sp))
            {
                return KitShared.M("ok", false, "errors", new List<object>
                {
                    KitShared.M("field", "", "code", "NOT_AN_OBJECT", "message", "spec must be a JSON object"),
                });
            }

            // 形状不对就等于没给（回到默认路径）
            Dictionary<string, object> ids;
            if (overrideIds is Dictionary<string, object> oi
                && Json.Get(oi, "slug") is string os && os.Length > 0
                && Json.Get(oi, "key") is string ok && ok.Length > 0)
                ids = KitShared.M("slug", os, "key", ok);
            else ids = EnemyKey(Json.Get(sp, "id"));
            Req(ids != null, "id", "BAD_ID", "id must contain at least one letter or digit", "e.g. \"frost_hound\"");
            var nameVal = Json.Get(sp, "name");
            Req(nameVal is string ns && JsTrim(ns).Length > 0, "name", "MISSING", "name is required");
            if (sp.ContainsKey("rank"))
                Req(Json.Get(sp, "rank") is string rk && ENEMY_RANKS.Contains(rk), "rank", "BAD_ENUM", "rank must be one of " + string.Join(", ", ENEMY_RANKS));
            if (sp.ContainsKey("applyWay"))
                Req(Json.Get(sp, "applyWay") is string aw && ENEMY_APPLY_WAYS.Contains(aw), "applyWay", "BAD_ENUM", "applyWay must be one of " + string.Join(", ", ENEMY_APPLY_WAYS));
            if (sp.ContainsKey("motion"))
                Req(Json.Get(sp, "motion") is string mo && ENEMY_MOTIONS.Contains(mo), "motion", "BAD_ENUM", "motion must be one of " + string.Join(", ", ENEMY_MOTIONS));
            if (sp.ContainsKey("dmgType"))
                Req(Json.Get(sp, "dmgType") is string dt && ENEMY_DMG_TYPES.Contains(dt), "dmgType", "BAD_ENUM", "dmgType must be one of " + string.Join(", ", ENEMY_DMG_TYPES));
            var st = Json.Get(sp, "stats") as Dictionary<string, object>;
            Req(st != null, "stats", "MISSING", "stats is required");
            if (st != null)
            {
                Req(IsFin(Json.Get(st, "maxHp")) && (double)Json.Get(st, "maxHp") > 0, "stats.maxHp", "BAD_NUMBER", "maxHp must be a positive number");
                foreach (var k in new[] { "atk", "def", "res", "moveSpeed" })
                    Req(IsFin(Json.Get(st, k)) && (double)Json.Get(st, k) >= 0, "stats." + k, "BAD_NUMBER", k + " must be a number >= 0");
                Req(IsFin(Json.Get(st, "bat")) && (double)Json.Get(st, "bat") > 0, "stats.bat", "BAD_NUMBER", "bat (attack interval, seconds) must be > 0");
                if (st.ContainsKey("blockCnt"))
                    Req(IsFin(Json.Get(st, "blockCnt")) && (double)Json.Get(st, "blockCnt") >= 0, "stats.blockCnt", "BAD_NUMBER", "blockCnt must be a number >= 0");
            }
            if (sp.ContainsKey("hitArea"))
            {
                var h = Json.Get(sp, "hitArea") as Dictionary<string, object>;
                Req(h != null && IsFin(Json.Get(h, "w")) && IsFin(Json.Get(h, "h"))
                    && (double)Json.Get(h, "w") > 0 && (double)Json.Get(h, "h") > 0,
                    "hitArea", "BAD_HIT_AREA", "hitArea needs positive w and h (tiles), and may carry dx/dy");
            }
            if (sp.ContainsKey("abilities") && !(Json.Get(sp, "abilities") is List<object>))
                Req(false, "abilities", "BAD_ABILITIES", "abilities must be an array of { text }");
            if (sp.ContainsKey("skills") && !(Json.Get(sp, "skills") is List<object>))
                Req(false, "skills", "BAD_SKILLS", "skills must be an array");
            if (errors.Count > 0) return KitShared.M("ok", false, "errors", errors);

            var motion = Json.Get(sp, "motion") as string ?? "WALK";
            var dmgType = Json.Get(sp, "dmgType") as string ?? "phys";
            var applyWay = Json.Get(sp, "applyWay") as string ?? "MELEE";
            var stats = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in ENEMY_STAT_DEFAULTS) stats[kv.Key] = Fin(Json.Get(st, kv.Key), (double)kv.Value);
            List<object> dmgTypesIn = Json.Get(sp, "dmgTypes") is List<object> dta ? dta : new List<object>();
            var dmgTypes = dmgTypesIn.Count > 0
                ? dmgTypesIn.Where(v => v is string s2 && ENEMY_DMG_TYPES.Contains(s2)).ToList()
                : new List<object>();
            stats["dmgType"] = dmgType;
            stats["dmgTypes"] = dmgTypes.Count > 0
                ? dmgTypes
                : (dmgType == "none" ? new List<object>() : new List<object> { dmgType });
            stats["motion"] = motion;
            stats["rangeRadius"] = Fin(Json.Get(st, "rangeRadius"), applyWay == "RANGED" ? 1.5 : 0);
            stats["rawRangeRadius"] = Fin(Json.Get(st, "rawRangeRadius"), (double)stats["rangeRadius"]);
            var imm = new Dictionary<string, object>(StringComparer.Ordinal);
            var immIn = Json.Get(sp, "immunities") as Dictionary<string, object>;
            foreach (var k in ENEMY_IMMUNITIES) imm[k] = immIn != null && Json.Get(immIn, k) is bool b && b;
            stats["immunities"] = imm;
            var otherImm = Json.Get(sp, "otherImmunities") is List<object> oia
                ? oia.Where(v => v is string).ToList()
                : new List<object>();
            stats["otherImmunities"] = otherImm;
            var beFactor = Fin(Json.Get(sp, "beFactor"), 1);
            var spine = Json.Get(sp, "spine") is string sps && sps.Length > 0 ? sps : null;
            if (spine == null)
                warnings.Add("no spine: the enemy renders with the fallback model. Reusing an existing enemy prefab id is the only way to get real art without shipping assets.");
            if (dmgType != "none" && applyWay == "RANGED" && !((double)stats["rangeRadius"] > 0))
                warnings.Add("a RANGED enemy with rangeRadius 0 can never reach anything");
            if (applyWay == "NONE" && dmgType != "none")
                warnings.Add("applyWay NONE but dmgType " + dmgType + ": the enemy cannot attack");

            var talentBb = Json.Get(sp, "talents") is Dictionary<string, object> tl && Json.Get(tl, "bb") is Dictionary<string, object> bb
                ? new Dictionary<string, object>(bb) : new Dictionary<string, object>(StringComparer.Ordinal);
            var abilities = new List<object>();
            if (Json.Get(sp, "abilities") is List<object> abIn)
            {
                foreach (var a in abIn)
                {
                    string text = a is string astr ? astr
                        : Json.Truthy(Get(a, "text")) ? DataUtils.JsString(Get(a, "text")) : "";
                    object format = Json.Truthy(Get(a, "format")) ? Get(a, "format") : "NORMAL";
                    abilities.Add(KitShared.M("text", text, "textRaw", text, "format", format));
                }
            }
            var skills = new List<object>();
            if (Json.Get(sp, "skills") is List<object> skIn) foreach (var s in skIn) skills.Add(Spread(s));
            var tags = Json.Get(sp, "tags") is List<object> tgIn
                ? tgIn.Where(t => t is string).ToList() : new List<object>();

            var enemy = KitShared.M(
                "key", ids["key"],
                "name", Json.Get(sp, "name"),
                "level", 0.0,
                "rank", Json.Get(sp, "rank") ?? "NORMAL",
                "handbookIndex", null,
                "desc", Json.Get(sp, "desc") ?? "",
                "descRaw", Json.Get(sp, "desc") ?? "",
                "applyWay", applyWay,
                "stats", stats,
                "abilities", abilities,
                "talents", KitShared.M("bb", talentBb, "bbStr", new Dictionary<string, object>(StringComparer.Ordinal)),
                "skills", skills,
                "notCountInTotal", Json.Get(sp, "notCountInTotal") is bool nct && nct,
                "tags", tags,
                "be", BattleEffectivenessOf(stats, beFactor),
                "beFactor", beFactor,
                "attrPower", AttrPowerOf(stats),
                "isFlyEnemy", !sp.ContainsKey("isFlyEnemy") ? motion == "FLY" : Json.Get(sp, "isFlyEnemy") is bool f && f,
                "tokenOnly", false,
                "acTypes", Json.Get(sp, "acTypes") is List<object> act
                    ? act.Where(t => t is string ts && ENEMY_AC_TYPES.Contains(ts)).ToList() : new List<object>(),
                "acType", Json.Get(sp, "acType") is string ac && ENEMY_AC_TYPES.Contains(ac) ? ac : null,
                "templateSlot", null,
                "summons", new List<object>(),
                "inactiveIn", new List<object>(),
                "seasonOverride", null,
                "iconId", ids["key"],
                "spine", spine,
                "modelScale", IsFin(Json.Get(sp, "modelScale")) ? Json.Get(sp, "modelScale") : null,
                "attackAnim", Json.Get(sp, "attackAnim") is Dictionary<string, object> aa ? new Dictionary<string, object>(aa) : null);

            if (Json.Get(sp, "hitArea") is Dictionary<string, object> ha)
                enemy["hitArea"] = KitShared.M("w", Json.Get(ha, "w"), "h", Json.Get(ha, "h"),
                    "dx", Fin(Json.Get(ha, "dx"), 0), "dy", Fin(Json.Get(ha, "dy"), 0));
            if (Json.Get(sp, "sp") is Dictionary<string, object> spd)
                enemy["sp"] = KitShared.M("type", Json.Get(spd, "type") ?? null,
                    "maxSp", Fin(Json.Get(spd, "maxSp"), 0), "initSp", Fin(Json.Get(spd, "initSp"), 0),
                    "increment", Fin(Json.Get(spd, "increment"), 0));
            return KitShared.M("ok", true, "enemy", enemy, "warnings", warnings);
        }

        // ---- 反推 spec ----

        /// <summary>把一份已发布的怪物记录变成可继续编辑的 spec。</summary>
        public static Dictionary<string, object> SpecFromEnemyRecord(object rec)
        {
            if (!(rec is Dictionary<string, object> r)) return null;
            var st = Json.Get(r, "stats") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var motion = Json.Get(st, "motion") is string sm && ENEMY_MOTIONS.Contains(sm)
                ? sm : Json.Get(r, "motion") is string rm && ENEMY_MOTIONS.Contains(rm) ? rm : "WALK";
            var dmgType = Json.Get(st, "dmgType") is string sd && ENEMY_DMG_TYPES.Contains(sd)
                ? sd : Json.Get(r, "dmgType") is string rd && ENEMY_DMG_TYPES.Contains(rd) ? rd : "phys";

            var abilities = new List<object>();
            if (Json.Get(r, "abilities") is List<object> abIn)
                foreach (var a in abIn)
                {
                    string text = a is string astr ? astr
                        : Json.Truthy(Get(a, "text")) ? DataUtils.JsString(Get(a, "text")) : "";
                    abilities.Add(KitShared.M("text", text, "format", Json.Truthy(Get(a, "format")) ? Get(a, "format") : "NORMAL"));
                }
            var talentBb = Json.Get(r, "talents") is Dictionary<string, object> tl && Json.Get(tl, "bb") is Dictionary<string, object> bb
                ? new Dictionary<string, object>(bb) : new Dictionary<string, object>(StringComparer.Ordinal);
            var skills = new List<object>();
            if (Json.Get(r, "skills") is List<object> skIn) foreach (var s in skIn) skills.Add(Spread(s));
            var tags = Json.Get(r, "tags") is List<object> tgIn ? tgIn.Where(t => t is string).ToList() : new List<object>();
            var imm = new Dictionary<string, object>(StringComparer.Ordinal);
            var immIn = Json.Get(st, "immunities") as Dictionary<string, object>;
            foreach (var k in ENEMY_IMMUNITIES) imm[k] = immIn != null && Json.Get(immIn, k) is bool b && b;
            var otherImm = Json.Get(st, "otherImmunities") is List<object> oia
                ? oia.Where(v => v is string).ToList() : new List<object>();

            var spec = KitShared.M(
                "id", "",
                "name", Json.Get(r, "name") is string nm ? nm : "",
                "rank", Json.Get(r, "rank") is string rk && ENEMY_RANKS.Contains(rk) ? rk : "NORMAL",
                "applyWay", Json.Get(r, "applyWay") is string aw && ENEMY_APPLY_WAYS.Contains(aw) ? aw : "MELEE",
                "motion", motion,
                "dmgType", dmgType,
                "desc", Json.Get(r, "desc") is string ds ? ds : "",
                "stats", new Dictionary<string, object>(StringComparer.Ordinal),
                "abilities", abilities,
                "talents", KitShared.M("bb", talentBb),
                "skills", skills,
                "tags", tags,
                "immunities", imm,
                "otherImmunities", otherImm);

            var stats = (Dictionary<string, object>)spec["stats"];
            foreach (var kv in ENEMY_STAT_DEFAULTS) stats[kv.Key] = Fin(Json.Get(st, kv.Key), (double)kv.Value);
            var derivedTypes = dmgType == "none" ? new List<object>() : new List<object> { dmgType };
            if (Json.Get(st, "dmgTypes") is List<object> dmt
                && RecordDiff.Stringify(dmt) != RecordDiff.Stringify(derivedTypes))
                spec["dmgTypes"] = dmt.Where(v => v is string s2 && ENEMY_DMG_TYPES.Contains(s2)).ToList();
            if (IsFin(Json.Get(st, "rawRangeRadius"))) stats["rawRangeRadius"] = Json.Get(st, "rawRangeRadius");
            if (Json.Get(r, "spine") is string spn && spn.Length > 0) spec["spine"] = spn;
            if (IsFin(Json.Get(r, "modelScale"))) spec["modelScale"] = Json.Get(r, "modelScale");
            if (IsFin(Json.Get(r, "beFactor"))) spec["beFactor"] = Json.Get(r, "beFactor");
            if (Json.Get(r, "hitArea") is Dictionary<string, object> ha)
                spec["hitArea"] = KitShared.M("w", Json.Get(ha, "w"), "h", Json.Get(ha, "h"),
                    "dx", Fin(Json.Get(ha, "dx"), 0), "dy", Fin(Json.Get(ha, "dy"), 0));
            if (Json.Get(r, "attackAnim") is Dictionary<string, object> aa)
                spec["attackAnim"] = new Dictionary<string, object>(aa);
            if (Json.Get(r, "acType") is string ac && ENEMY_AC_TYPES.Contains(ac)) spec["acType"] = ac;
            if (Json.Get(r, "acTypes") is List<object> acts)
                spec["acTypes"] = acts.Where(v => v is string ts && ENEMY_AC_TYPES.Contains(ts)).ToList();
            if (Json.Get(r, "sp") is Dictionary<string, object> spd)
                spec["sp"] = KitShared.M("type", Json.Get(spd, "type") ?? null,
                    "maxSp", Fin(Json.Get(spd, "maxSp"), 0), "initSp", Fin(Json.Get(spd, "initSp"), 0),
                    "increment", Fin(Json.Get(spd, "increment"), 0));
            if (Json.Get(r, "notCountInTotal") is bool nct && nct) spec["notCountInTotal"] = true;
            if (r.ContainsKey("isFlyEnemy")) spec["isFlyEnemy"] = Json.Get(r, "isFlyEnemy") is bool f && f;
            return spec;
        }

        // ---- 校验 ----

        /// <summary>校验一条怪物记录（推导量会被复算并比对）。</summary>
        public static List<object> ValidateEnemy(object rec, Dictionary<string, object> opts = null)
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

            if (!(rec is Dictionary<string, object> r))
            {
                Err("", "NOT_AN_OBJECT", "record must be a JSON object");
                return outp;
            }
            object keyObj = opts != null && opts.TryGetValue("key", out var kv) && kv != null ? kv : Json.Get(r, "key");
            if (!(keyObj is string key) || !ID_RE.IsMatch(key))
                Err("key", "BAD_ID", "\"" + JsText(keyObj) + "\" is not a usable enemy key");
            if (r.ContainsKey("key") && !Equals(Json.Get(r, "key"), keyObj))
                Err("key", "ID_MISMATCH", "key \"" + JsText(Json.Get(r, "key")) + "\" does not equal its map key \"" + JsText(keyObj) + "\"");

            var official = new HashSet<string>(StringComparer.Ordinal);
            if (opts != null && opts.TryGetValue("officialIds", out var oid))
            {
                if (oid is HashSet<string> hs) foreach (var x in hs) official.Add(x);
                else if (oid is List<object> ol) foreach (var x in ol) if (x is string xs) official.Add(xs);
            }
            if (keyObj is string kstr && official.Contains(kstr))
                Err("key", "OFFICIAL_ID_COLLISION", "\"" + kstr + "\" already exists in the official data",
                    "replace it only on purpose: add \"enemies:" + kstr + "\" to the pack's overrides");

            if (!(Json.Get(r, "name") is string nm) || JsTrim(nm).Length == 0)
                Err("name", "MISSING", "name is required");
            if (!(Json.Get(r, "rank") is string rk) || !ENEMY_RANKS.Contains(rk))
                Err("rank", "BAD_ENUM", "rank must be one of " + string.Join(", ", ENEMY_RANKS));
            if (!(Json.Get(r, "applyWay") is string aw) || !ENEMY_APPLY_WAYS.Contains(aw))
                Err("applyWay", "BAD_ENUM", "applyWay must be one of " + string.Join(", ", ENEMY_APPLY_WAYS));

            var st = Json.Get(r, "stats") as Dictionary<string, object>;
            if (st == null) Err("stats", "MISSING", "stats is required");
            else
            {
                if (!(IsFin(Json.Get(st, "maxHp")) && (double)Json.Get(st, "maxHp") > 0))
                    Err("stats.maxHp", "BAD_NUMBER", "maxHp must be a positive number");
                foreach (var k in new[] { "atk", "def", "res", "moveSpeed" })
                    if (!(IsFin(Json.Get(st, k)) && (double)Json.Get(st, k) >= 0))
                        Err("stats." + k, "BAD_NUMBER", k + " must be a number >= 0");
                if (!(IsFin(Json.Get(st, "bat")) && (double)Json.Get(st, "bat") > 0))
                    Err("stats.bat", "BAD_NUMBER", "bat must be > 0");
                if (!(Json.Get(st, "motion") is string sm) || !ENEMY_MOTIONS.Contains(sm))
                    Err("stats.motion", "BAD_ENUM", "motion must be one of " + string.Join(", ", ENEMY_MOTIONS));
                if (!(Json.Get(st, "dmgType") is string sd) || !ENEMY_DMG_TYPES.Contains(sd))
                    Err("stats.dmgType", "BAD_ENUM", "dmgType must be one of " + string.Join(", ", ENEMY_DMG_TYPES));
                if (!(Json.Get(st, "immunities") is Dictionary<string, object>))
                    Err("stats.immunities", "MISSING", "immunities must be an object of booleans");

                var wantBe = BattleEffectivenessOf(st, Fin(Json.Get(r, "beFactor"), 1));
                if (r.ContainsKey("be") && !Equals(Json.Get(r, "be"), wantBe))
                    Err("be", "STALE_DERIVED", "be is " + JsText(Json.Get(r, "be")) + " but the stats give " + JsText(wantBe),
                        "re-derive it (it drives the per-faction enemy replacement count)");
                double wantPower = AttrPowerOf(st);
                bool pricedFromDatabase = Json.Get(r, "seasonOverride") is List<object> so && so.Count > 0;
                if (!pricedFromDatabase && r.ContainsKey("attrPower")
                    && Math.Abs(Json.Num(Json.Get(r, "attrPower")) - wantPower) > 1e-6)
                    Err("attrPower", "STALE_DERIVED", "attrPower is " + JsText(Json.Get(r, "attrPower"))
                        + " but the stats give " + JsText(wantPower), "re-derive it");
                if (!r.ContainsKey("be")) Err("be", "MISSING_DERIVED", "be is missing: it is derived, not authored");
                if (!r.ContainsKey("attrPower")) Err("attrPower", "MISSING_DERIVED", "attrPower is missing: it is derived, not authored");
            }

            if (Json.Get(r, "tokenOnly") is bool to && to)
                Warn("tokenOnly", "TOKEN_ONLY", "tokenOnly is true: the enemy can only be spawned by a token, never by a wave");
            if (!(Json.Get(r, "abilities") is List<object>)) Err("abilities", "BAD_ABILITIES", "abilities must be an array");
            if (!(Json.Get(r, "skills") is List<object>)) Err("skills", "BAD_SKILLS", "skills must be an array");
            if (!(Json.Get(r, "tags") is List<object>)) Err("tags", "BAD_TAGS", "tags must be an array");
            if (!(Json.Get(r, "talents") is Dictionary<string, object>)) Err("talents", "BAD_TALENTS", "talents must be an object (use { bb: {} } for none)");
            if (!Json.Truthy(Json.Get(r, "spine"))) Warn("spine", "NO_SPINE", "no spine: the enemy renders with the fallback model");
            if (Json.Get(r, "isFlyEnemy") is bool fly && fly && st != null && !(Json.Get(st, "motion") is string mm && mm == "FLY"))
                Warn("isFlyEnemy", "FLY_MISMATCH", "isFlyEnemy is true but motion is not FLY");
            if (st != null && Json.Get(st, "motion") is string m2 && m2 == "FLY" && Json.Get(r, "isFlyEnemy") is bool f2 && !f2)
                Warn("isFlyEnemy", "FLY_MISMATCH", "motion is FLY but isFlyEnemy is false: ground-only operators could hit it");
            return outp;
        }

        /// <summary>校验结果里的错误。</summary>
        public static List<object> EnemyErrors(object issues)
        {
            if (!(issues is List<object> list)) return new List<object>();
            return list.Where(i => i is Dictionary<string, object> d && Json.Get(d, "severity") is string s && s == "error").ToList();
        }

        /// <summary>编辑器 / CLI 用的一行战力读数。</summary>
        public static string EnemyPowerLine(object rec)
        {
            var st = rec is Dictionary<string, object> rd && Json.Get(rd, "stats") is Dictionary<string, object> std
                ? std : new Dictionary<string, object>(StringComparer.Ordinal);
            object attr = Get(rec, "attrPower") ?? AttrPowerOf(st);
            object be = Get(rec, "be") ?? BattleEffectivenessOf(st, Get(rec, "beFactor") ?? 1.0);
            object beFactor = Get(rec, "beFactor") ?? 1.0;
            return "attrPower " + JsText(attr) + " · be " + JsText(be) + " (beFactor " + JsText(beFactor) + ")";
        }
    }
}
