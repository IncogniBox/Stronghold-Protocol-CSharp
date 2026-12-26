// Stronghold.Sim / Records.cs
//
// 逐行移植自原工程 shared/plugins/records.js：紧凑记录 → 既有 DATA.md 形态（DESIGN §34.5，不替换任何官方记录）。
// 干员的元数据检查（operatorMetadataProblems）、kit / talentMods 的 behavior、干员（chess + DIY 两个身份）、
// 一般记录（choices / modes / 其余表），以及纯原子入口 expandRecords。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class Records
    {
        /// <summary>把一条 fail 当异常抛出；expandRecords 收集成 problems。</summary>
        sealed class RecordError : Exception
        {
            public readonly Dictionary<string, object> problem;
            public RecordError(Dictionary<string, object> p) : base((string)p["message"]) { problem = p; }
        }

        public static readonly List<object> PROFESSIONS = new List<object>
        {
            "PIONEER", "WARRIOR", "TANK", "SNIPER", "CASTER", "MEDIC", "SUPPORT", "SPECIAL",
        };
        static readonly List<object> POSITIONS = new List<object> { "MELEE", "RANGED" };
        static readonly List<object> AS_MODES = new List<object> { "chess", "diy", "both" };

        /// <summary>[ASSUMED] 只给新干员的简单可玩缺省值；显式写出的值优先。</summary>
        public static readonly Dictionary<string, object> STATS = KitShared.M(
            "maxHp", 1000.0, "atk", 100.0, "def", 0.0, "res", 0.0, "cost", 10.0, "blockCnt", 1.0, "bat", 1.0,
            "aspd", 100.0, "respawnTime", 70.0, "spRecovery", 1.0, "hpRecoveryPerSec", 0.0, "moveSpeed", 1.0,
            "tauntLevel", 0.0, "massLevel", 0.0, "deployLimit", 1.0, "deckStack", 0.0);

        static readonly Regex TEXT_BB = new Regex("\\{(-?)([^{}:]+)(?::(0(?:\\.0{1,6})?%?))?\\}",
            RegexOptions.CultureInvariant);
        static readonly Regex TEXT_TAG = new Regex("<[@$][^>]*>|</>", RegexOptions.CultureInvariant);

        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool IsObj(object v) => v is Dictionary<string, object>;
        static bool Truthy(object v) => Json.Truthy(v);

        static Dictionary<string, object> Problem(string code, object path, string message)
            => KitShared.M("code", code, "path", path, "message", message);

        static void Fail(string code, object at, string msg) => throw new RecordError(Problem(code, at, msg));

        static Dictionary<string, object> FromPluginProblem(PluginProblem p)
            => KitShared.M("code", p.code, "path", p.path, "message", p.message);

        /// <summary>JS 的 String(number)（整数不带小数点）。</summary>
        static string JsNum(double v) => GameLogicShared.JsNum(v);

        /// <summary>JS 的 toFixed（小数位 0–6；四舍五入按二进制实际值）。</summary>
        static string ToFixed(double v, int decimals)
        {
            if (Math.Abs(v) >= 1e21) return JsNum(v);
            var r = Math.Round(v, decimals, MidpointRounding.AwayFromZero);
            if (r == 0) r = 0; // 归掉 -0
            return r.ToString("F" + decimals.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        }

        /// <summary>compact 文本：`{bb:0%}` 约定（玩法数字不变）。</summary>
        public static Dictionary<string, object> Text(object x)
        {
            var xd = x as Dictionary<string, object>;
            var rawObj = Get(xd, "descRaw") ?? Get(xd, "desc");
            var raw = rawObj is string rs ? rs : "";
            var bb = new Dictionary<string, object>(StringComparer.Ordinal);
            if (Get(xd, "bb") is Dictionary<string, object> bbIn)
                foreach (var kv in bbIn) bb[kv.Key.ToLowerInvariant()] = kv.Value;
            var bbStr = Get(xd, "bbStr");
            var filled = TEXT_BB.Replace(raw, m =>
            {
                var neg = m.Groups[1].Value == "-";
                var key = m.Groups[2].Value;
                var hasFmt = m.Groups[3].Success;
                var fmt = hasFmt ? m.Groups[3].Value : null;
                var nObj = bb.TryGetValue(key.ToLowerInvariant(), out var nv) ? nv : null;
                if (!(nObj is double n))
                {
                    var fallback = Get(bbStr, key);
                    return fallback != null ? DataUtils.JsString(fallback) : m.Value;
                }
                var value = (neg ? -n : n) * (hasFmt && fmt.EndsWith("%", StringComparison.Ordinal) ? 100 : 1);
                int decimals = 0;
                if (hasFmt)
                {
                    var noPct = fmt.Replace("%", "");
                    var dot = noPct.IndexOf('.');
                    if (dot >= 0) decimals = noPct.Length - dot - 1;
                }
                var text = hasFmt ? ToFixed(value, decimals) : JsNum(value);
                return text + (hasFmt && fmt.EndsWith("%", StringComparison.Ordinal) ? "%" : "");
            });
            var desc = TEXT_TAG.Replace(filled, "");
            var outp = KitShared.M("bb", new Dictionary<string, object>(StringComparer.Ordinal),
                "bbStr", new Dictionary<string, object>(StringComparer.Ordinal), "rangeGrid", null);
            if (xd != null) foreach (var kv in xd) outp[kv.Key] = kv.Value;
            outp["desc"] = desc;
            outp["descRaw"] = filled;
            return outp;
        }

        static void Apply(Dictionary<string, object> dst, Dictionary<string, object> src)
        {
            foreach (var kv in src) dst[kv.Key] = kv.Value;
        }

        /// <summary>干员的元数据（CLI 也能在不组装、不执行插件代码的情况下检查）。</summary>
        public static List<object> OperatorMetadataProblems(object rObj, string pluginId, object data = null)
        {
            var outp = new List<object>();
            if (!(rObj is Dictionary<string, object> r) || !(Get(r, "op") is double op) || op != 1) return outp;
            void Bad(string code, string at, string msg) => outp.Add(Problem(code, at, msg));

            var chess = Get(r, "chess") as Dictionary<string, object>;
            if (chess != null && chess.ContainsKey("hidden") && !(chess["hidden"] is bool))
                Bad("PLUGIN_RECORD_HIDDEN", "chess.hidden", "boolean required");
            if (chess != null && chess.ContainsKey("ids"))
            {
                var ids = chess["ids"];
                var idsD = ids as Dictionary<string, object>;
                var normal = Get(idsD, "normal");
                var elite = Get(idsD, "elite");
                bool idPresent = chess.ContainsKey("id") && chess["id"] != null;
                if (!IsObj(ids) || idsD.Count != 2 || !DataUtils.RecordId(normal, pluginId, "chess_x")
                    || !DataUtils.RecordId(elite, pluginId, "chess_x") || Equals(normal, elite) || idPresent)
                    Bad("PLUGIN_RECORD_PAIR", "chess.ids",
                        "distinct normal/elite ids in this plugin namespace; do not also set chess.id");
            }
            if (r.ContainsKey("art") && !PluginSkillSpec.MatchesSchema(r["art"], RecordsSchema.OPERATOR_ART_SCHEMA))
                Bad("PLUGIN_RECORD_ART", "art", "ref or assets must contain asset ids, never paths or URLs");
            if (r.ContainsKey("origin"))
            {
                if (!PluginSkillSpec.MatchesSchema(r["origin"], RecordsSchema.OPERATOR_ORIGIN_SCHEMA))
                    Bad("PLUGIN_RECORD_ORIGIN", "origin", "charId or chessId required");
                else if (data != null)
                {
                    var od = r["origin"] as Dictionary<string, object>;
                    var charId = Get(od, "charId");
                    var chessId = Get(od, "chessId");
                    // [ASSUMED] 出处只命名已安装的官方记录；不继承 stats / kits / art。
                    Dictionary<string, object> chessRec = null;
                    if (Truthy(chessId) && !DataUtils.JsString(chessId).StartsWith("chess_x_", StringComparison.Ordinal))
                        chessRec = Get(Get(data, "chess"), DataUtils.JsString(chessId)) as Dictionary<string, object>;
                    bool charFound = false;
                    if (Truthy(charId) && !DataUtils.JsString(charId).StartsWith("char_x_", StringComparison.Ordinal))
                    {
                        charFound = Truthy(Get(Get(Get(data, "backups"), "units"), DataUtils.JsString(charId)));
                        if (!charFound && Get(data, "chess") is Dictionary<string, object> chessAll)
                            foreach (var cv in chessAll.Values)
                                if (cv is Dictionary<string, object> cd && Equals(Get(cd, "charId"), charId)) { charFound = true; break; }
                    }
                    if ((Truthy(chessId) && chessRec == null)
                        || (Truthy(charId) && !charFound)
                        || (chessRec != null && Truthy(charId) && !Equals(Get(chessRec, "charId"), charId)))
                        Bad("PLUGIN_RECORD_ORIGIN", "origin", "official source missing or its character differs");
                }
            }
            return outp;
        }

        static Dictionary<string, object> Behavior(object kit, object talentMods, string pluginId,
            Func<object, Dictionary<string, object>, Dictionary<string, object>> validateDsl)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (Equals(kit, "generic") || kit == null) { /* generic fallback */ }
            else if (!(kit is Dictionary<string, object> kd) || kd.Count != 1)
                Fail("PLUGIN_RECORD_TYPE", "kit", "choose one kit source");
            else if (Get(kd, "ref") is string kitRef) outp["kitRef"] = kitRef;
            else if (IsObj(Get(kd, "spec")))
            {
                var errors = PluginSkillSpec.ValidateSkillSpec(Get(kd, "spec"));
                if (errors.Count > 0) throw new RecordError(FromPluginProblem(errors[0]));
                outp["skillSpec"] = Get(kd, "spec");
            }
            else if (kd.ContainsKey("dsl") && kd["dsl"] != null)
            {
                // [ASSUMED] 省略 spec.pluginId 允许；写了就必须是宿主。
                if (validateDsl == null)
                    Fail("PLUGIN_RECORD_TYPE", "kit.dsl", "a DSL kit needs the content-set builder (no validator given)");
                var checkedObj = validateDsl(kd["dsl"], KitShared.M("bounds", true));
                if (!Equals(Get(checkedObj, "ok"), true))
                {
                    var first = (Get(checkedObj, "problems") as List<object>)?.FirstOrDefault() as Dictionary<string, object>;
                    var pPath = Get(first, "path");
                    Fail((string)Get(first, "code"),
                        Truthy(pPath) ? "kit.dsl." + DataUtils.JsString(pPath) : "kit.dsl",
                        DataUtils.JsString(Get(first, "zh")));
                }
                var dsl = kd["dsl"] as Dictionary<string, object>;
                if (dsl != null && dsl.ContainsKey("pluginId") && dsl["pluginId"] != null
                    && !Equals(dsl["pluginId"], pluginId))
                    Fail("PLUGIN_DSL_PLUGIN_ID", "kit.dsl.pluginId", "spec pluginId must match the host plugin");
                outp["dsl"] = kd["dsl"];
                outp["pluginId"] = pluginId;
            }
            else Fail("PLUGIN_RECORD_TYPE", "kit", "kit must be generic, ref, a JSON spec, or dsl");
            if (talentMods != null)
            {
                if (Truthy(Get(outp, "kitRef")))
                    Fail("PLUGIN_SKILL_SPEC", "talentMods", "talentMods belong with a JSON SkillSpec, not kit.ref");
                if (!PluginSkillSpec.MatchesSchema(talentMods, PluginSkillSpec.MODS_SCHEMA))
                    Fail("PLUGIN_SKILL_SPEC", "talentMods", "unknown or ill-typed permanent mod");
                outp["talentMods"] = talentMods;
            }
            return outp;
        }

        /// <summary>紧凑干员 → chess 记录（as 含 chess）与 DIY 备份（as 含 diy）。</summary>
        static void OperatorRecord(Dictionary<string, object> data, object rObj, string pluginId,
            Func<object, Dictionary<string, object>, Dictionary<string, object>> validateDsl)
        {
            var r = (Dictionary<string, object>)rObj;
            if (!(Get(r, "op") is double opv && opv == 1)
                || !DataUtils.RecordId(Get(r, "charId"), pluginId, "char_x"))
                Fail("PLUGIN_RECORD_ID", "charId", "namespaced charId required");
            if (!AS_MODES.Contains(Get(r, "as")) || !(Get(r, "name") is string name && name.Length > 0)
                || !PROFESSIONS.Contains(Get(r, "profession")) || !POSITIONS.Contains(Get(r, "position"))
                || !(Get(r, "subProfessionId") is string)
                || !(Get(r, "rarity") is double rarity && Integer(rarity) && rarity >= 1 && rarity <= 6))
                Fail("PLUGIN_RECORD_TYPE", Get(r, "charId"),
                    "operator identity, profession, position, rarity and as are required");
            var formsIn = Get(r, "forms") as Dictionary<string, object>;
            if (!IsObj(Get(formsIn, "normal")) || !IsObj(Get(formsIn, "elite")))
                Fail("PLUGIN_RECORD_TYPE", Get(r, "charId"), "normal and elite forms required");
            var b = Behavior(Get(r, "kit"), Get(r, "talentMods"), pluginId, validateDsl);

            // [ASSUMED] 借来的语音用声库 ID，连同该声库的浏览器语音偏好。
            var artObj = Get(r, "art") as Dictionary<string, object>;
            var art = Get(artObj, "ref") ?? Get(r, "charId");
            var assets = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["avatar"] = art, ["avatarGolden"] = art, ["portrait"] = art, ["portraitGolden"] = art,
                ["spine"] = art,
                ["subProfIcon"] = "sub_" + DataUtils.JsString(Get(r, "subProfessionId")) + "_icon",
            };
            if (Truthy(Get(artObj, "ref"))) assets["voice"] = Get(artObj, "ref");
            if (Get(artObj, "assets") is Dictionary<string, object> artAssets)
                foreach (var kv in artAssets) assets[kv.Key] = kv.Value;
            var unit = KitShared.M(
                "charId", Get(r, "charId"), "name", Get(r, "name"),
                "appellation", Get(r, "appellation") ?? Get(r, "name"),
                "rarity", Get(r, "rarity"), "profession", Get(r, "profession"),
                "subProfessionId", Get(r, "subProfessionId"),
                "subProfessionName", Get(r, "subProfessionName") ?? "",
                "position", Get(r, "position"),
                "nationId", Get(r, "nationId"),
                "isNotObtainable", false,
                "assets", assets,
                "moduleNames", new Dictionary<string, object>(StringComparer.Ordinal),
                "standsIn", new List<object>(),
                "forms", new Dictionary<string, object>(StringComparer.Ordinal));
            Apply(unit, b);
            if (Truthy(Get(r, "origin"))) unit["origin"] = DataUtils.Clone(Get(r, "origin"));

            Dictionary<string, object> Form(string which, Dictionary<string, object> status)
            {
                var f = Get(formsIn, which) as Dictionary<string, object>;
                if (!IsObj(Get(f, "stats")) || !(Get(f, "rangeGrid") is List<object>))
                    Fail("PLUGIN_RECORD_TYPE", Get(r, "charId"), "each form needs stats and rangeGrid");
                var skills = (Get(f, "skills") ?? Get(r, "skills")) as List<object>;
                if (skills == null || skills.Count == 0
                    || skills.Count(s => Equals(Get(s, "default"), true)) != 1)
                    Fail("PLUGIN_RECORD_SKILLS", Get(r, "charId"), "skills need exactly one default");
                var expanded = new List<object>();
                for (int index = 0; index < skills.Count; index++)
                {
                    var s = skills[index] as Dictionary<string, object>;
                    if (s == null
                        || (!DataUtils.RecordId(Get(s, "skillId"), pluginId, "skx") && !Truthy(Get(b, "kitRef"))))
                        Fail("PLUGIN_RECORD_ID", Get(r, "charId"),
                            "skillId must be namespaced (kitRef may retain the official skill ids)");
                    if (Get(s, "skillSpec") != null
                        && PluginSkillSpec.ValidateSkillSpec(Get(s, "skillSpec")).Count > 0)
                        Fail("PLUGIN_SKILL_SPEC", Get(s, "skillId"), "invalid per-skill spec");
                    var fields = new Dictionary<string, object>(s, StringComparer.Ordinal);
                    fields.Remove("default");
                    var sk = KitShared.M(
                        "skillId", Get(s, "skillId"), "iconId", Get(s, "skillId"), "name", "",
                        "level", Get(status, "skillLevel"), "index", (double)index);
                    Apply(sk, Text(new Dictionary<string, object>(StringComparer.Ordinal)));
                    sk["skillType"] = "MANUAL";
                    sk["durationType"] = "NONE";
                    sk["duration"] = 0.0;
                    sk["spType"] = "INCREASE_WITH_TIME";
                    sk["spCost"] = 0.0;
                    sk["initSp"] = 0.0;
                    sk["maxChargeTime"] = 1.0;
                    sk["increment"] = 1.0;
                    sk["rangeId"] = null;
                    sk["prefabId"] = null;
                    sk["overrideTokenKey"] = null;
                    sk["trigger"] = KitShared.M("rule", "DEFAULT", "rawRule", "DEFAULT", "customRangeGrid", null);
                    Apply(sk, Text(fields));
                    if (s.ContainsKey("default")) sk["isDefault"] = s["default"];
                    expanded.Add(sk);
                }
                var dmgType = Get(f, "dmgType") ?? Get(r, "dmgType")
                    ?? (Equals(Get(r, "profession"), "MEDIC") ? "heal"
                        : Equals(Get(r, "profession"), "CASTER") ? "arts" : "phys");
                var attackKind = Get(f, "attackKind") ?? Get(r, "attackKind")
                    ?? (Equals(dmgType, "heal") ? "heal"
                        : Equals(Get(r, "position"), "RANGED") ? "ranged" : "melee");
                // [ASSUMED] 近战 compact 形态可以只写 placeOnRanged: true；其它值与远程干员上的该标志都不保留。
                bool placeOnRanged = Equals(Get(r, "position"), "MELEE") && Equals(Get(f, "placeOnRanged"), true);
                var stats = new Dictionary<string, object>(STATS, StringComparer.Ordinal);
                if (Get(f, "stats") is Dictionary<string, object> fs) Apply(stats, fs);
                var talentSrc = (Get(f, "talents") ?? Get(r, "talents") ?? new List<object>()) as List<object>
                    ?? new List<object>();
                var talents = new List<object>();
                for (int index = 0; index < talentSrc.Count; index++)
                {
                    var t = KitShared.M("index", (double)index, "name", "", "tokenKey", null, "hidden", false,
                        "fromModule", false);
                    Apply(t, Text(talentSrc[index]));
                    talents.Add(t);
                }
                var cannon = Get(r, "projectile") ?? (Equals(attackKind, "melee") ? "none"
                    : Equals(dmgType, "heal") ? "orb" : Equals(dmgType, "arts") ? "bolt" : "arrow");
                var form = KitShared.M(
                    "status", status, "stats", stats,
                    "immunities", new Dictionary<string, object>(StringComparer.Ordinal),
                    "rangeId", null, "rangeGrid", Get(f, "rangeGrid"),
                    "dmgType", dmgType, "attackKind", attackKind,
                    "projectile", cannon,
                    "canHitFly", Get(r, "canHitFly") ?? (Equals(attackKind, "ranged")
                        && !Equals(Get(r, "subProfessionId"), "fortress")),
                    "targetPriority", Get(r, "targetPriority"),
                    "trait", Text(Get(f, "trait") ?? Get(r, "trait")),
                    "talents", talents, "skills", expanded,
                    "modules", new List<object>(), "tokens", new List<object>(), "displayTokens", new List<object>());
                Apply(form, b);
                if (placeOnRanged) form["placeOnRanged"] = true;
                return form;
            }

            var asMode = Get(r, "as");
            if (!Equals(asMode, "diy"))
            {
                var c = Get(r, "chess") as Dictionary<string, object>;
                var tierObj = Get(c, "tier");
                var econ = Get(Get(data, "config"), "economy") as Dictionary<string, object>;
                Dictionary<string, object> eco = null;
                var tierKey = DataUtils.JsString(tierObj);
                var statusEntry = Get(Get(econ, "chessStatus"), tierKey);
                if (Truthy(statusEntry))
                    eco = KitShared.M("status", statusEntry,
                        "price", Get(Get(econ, "chessPrice"), tierKey),
                        "sellPrice", Get(Get(econ, "chessSell"), tierKey));
                var bonds = Get(c, "bonds") as List<object>;
                if (!(tierObj is double tier && Integer(tier) && tier >= 1 && tier <= 6)
                    || bonds == null || bonds.Count == 0 || eco == null)
                    Fail("PLUGIN_RECORD_TYPE", Get(r, "charId"), "chess needs tier 1–6 and bonds");
                var charId = (string)Get(r, "charId");
                var stemObj = Get(c, "id");
                var stem = stemObj != null ? DataUtils.JsString(stemObj)
                    : Regex.Replace(charId, "^char_x_", "chess_x_");
                var idsO = Get(c, "ids") as Dictionary<string, object>;
                var baseIdObj = Get(idsO, "normal");
                var baseId = baseIdObj != null ? DataUtils.JsString(baseIdObj)
                    : Regex.Replace(stem, "_[ab]$", "") + "_a";
                var goldenIdObj = Get(idsO, "elite");
                var goldenId = goldenIdObj != null ? DataUtils.JsString(goldenIdObj)
                    : Regex.Replace(baseId, "_a$", "") + "_b";
                if (baseId == goldenId) Fail("PLUGIN_RECORD_ID", "chess.ids", "normal and elite ids must differ");
                if (!DataUtils.RecordId(baseId, pluginId, "chess_x")
                    || !DataUtils.RecordId(goldenId, pluginId, "chess_x"))
                    Fail("PLUGIN_RECORD_ID", stem, "invalid chess id");
                var chessMap = Get(data, "chess") as Dictionary<string, object>;
                foreach (var golden in new[] { false, true })
                {
                    var id = golden ? goldenId : baseId;
                    var which = golden ? "elite" : "normal";
                    if (DataUtils.Own(chessMap, id))
                        Fail("PLUGIN_RECORD_EXISTS", id, "use patches to change existing records");
                    var quality = golden ? "golden" : "normal";
                    var status = (Dictionary<string, object>)DataUtils.Clone(Get(Get(eco, "status"), quality));
                    var f = Form(which, status);
                    double skillIndex = 0;
                    foreach (var sRaw in (List<object>)f["skills"])
                        if (Truthy(Get(sRaw, "isDefault"))) { skillIndex = (double)Get(sRaw, "index"); break; }
                    object garrison;
                    if (Get(c, "garrisonIds") is Dictionary<string, object> gObj)
                        garrison = Get(gObj, quality) ?? new List<object>();
                    else garrison = Get(c, "garrisonIds") ?? new List<object>();
                    object price;
                    if (Get(c, "price") is Dictionary<string, object> priceObj) price = Get(priceObj, quality);
                    else price = Get(c, "price") ?? Get(Get(eco, "price"), quality);
                    var identity = KitShared.M(
                        "chessId", id, "baseId", baseId, "goldenId", goldenId, "isGolden", golden,
                        "tier", tierObj,
                        "identifier", Get(c, "identifier") ?? 10000.0,
                        "shopSortId", Get(c, "shopSortId") ?? 10000.0,
                        "isHidden", Equals(Get(c, "hidden"), true),
                        "isDiy", false,
                        "visible", !Equals(Get(c, "hidden"), true),
                        "chessType", "PRESET",
                        "backup", KitShared.M("charId", charId, "tmplId", null, "skillIndex", skillIndex,
                            "uniEquipId", null, "potRank", 0.0),
                        "bonds", bonds,
                        "garrisonIds", garrison,
                        "price", price,
                        "sellPrice", Get(c, "sellPrice") ?? Get(Get(eco, "sellPrice"), quality) ?? 1.0,
                        "upgradeNum", golden ? 0.0 : (Get(econ, "mergeCount") ?? 3.0),
                        "upgradeChessId", golden ? null : goldenId,
                        "status", status);
                    var composed = StandIn.ComposeUnitRecord(identity, unit, f, skillIndex);
                    if (Get(composed, "skill") is Dictionary<string, object> sk) sk.Remove("isDefault");
                    chessMap[id] = composed;
                }
                foreach (var bondRaw in bonds)
                {
                    var bond = Get(Get(data, "bonds"), DataUtils.JsString(bondRaw)) as Dictionary<string, object>;
                    if (bond == null) Fail("PLUGIN_DATA_REFERENCE", bondRaw, "unknown bond");
                    var members = Get(bond, "members") as List<object> ?? new List<object>();
                    var newMembers = new List<object>(members) { baseId };
                    bond["members"] = newMembers;
                    if (!Equals(Get(c, "hidden"), true))
                    {
                        var visible = Get(bond, "visibleMembers") as List<object> ?? new List<object>();
                        bond["visibleMembers"] = new List<object>(visible) { baseId };
                    }
                }
            }

            if (!Equals(asMode, "chess"))
            {
                var backups = Get(data, "backups") as Dictionary<string, object>;
                var diy = Get(backups, "diy") as Dictionary<string, object>;
                var units = Get(backups, "units") as Dictionary<string, object>;
                if (diy == null || DataUtils.Own(units, (string)Get(r, "charId")))
                    Fail("PLUGIN_RECORD_EXISTS", Get(r, "charId"), "DIY data missing or unit already exists");
                var slots = Get(diy, "slots") as Dictionary<string, object>;
                var unitForms = (Dictionary<string, object>)Get(unit, "forms");
                if (slots != null)
                    foreach (var slotKey in slots.Keys)
                    {
                        var slotInfo = Get(slots, slotKey) as Dictionary<string, object>;
                        var goldenId = Get(slotInfo, "goldenId");
                        foreach (var cRaw in new[]
                                 {
                                     Get(Get(data, "chess"), slotKey),
                                     Get(Get(data, "chess"), goldenId == null ? null : DataUtils.JsString(goldenId)),
                                 })
                        {
                            var c = (Dictionary<string, object>)cRaw;
                            var f = Form(Truthy(Get(c, "isGolden")) ? "elite" : "normal",
                                (Dictionary<string, object>)DataUtils.Clone(Get(c, "status")));
                            var keep = new List<object>();
                            foreach (var sRaw in (List<object>)f["skills"])
                            {
                                var sd = new Dictionary<string, object>((Dictionary<string, object>)sRaw,
                                    StringComparer.Ordinal);
                                sd.Remove("isDefault");
                                keep.Add(sd);
                            }
                            var copy = new Dictionary<string, object>(f, StringComparer.Ordinal) { ["skills"] = keep };
                            unitForms[StandIn.StatusKey(Get(c, "status") as Dictionary<string, object>)] = copy;
                        }
                    }
                units[(string)Get(r, "charId")] = unit;
                // [ASSUMED] 两种身份都隐藏的干员也不出现在 DIY 可选池。
                if (!Truthy(Get(Get(r, "chess"), "hidden")))
                    ((List<object>)Get(diy, "ownedPool")).Add(Get(r, "charId"));
                var chess2 = Get(r, "chess") as Dictionary<string, object>;
                var powers = Get(r, "powers") ?? new List<object>();
                var bondList = Get(chess2, "bonds")
                    ?? new List<object> { Get(Get(Get(data, "config"), "economy"), "fallbackBondId") };
                ((Dictionary<string, object>)Get(diy, "operators"))[(string)Get(r, "charId")] = KitShared.M(
                    "name", Get(r, "name"), "rarity", Get(r, "rarity"),
                    "profession", Get(r, "profession"), "subProfessionId", Get(r, "subProfessionId"),
                    "obtainable", !Truthy(Get(chess2, "hidden")), "powers", powers, "bonds", bondList);
            }
        }

        static bool Integer(double d) => !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;

        /// <summary>一般记录：{ file, id, base?, set? | value? }；modes 继承一个官方 base。</summary>
        static void GenericRecord(Dictionary<string, object> data, object rObj, string pluginId)
        {
            var r = (Dictionary<string, object>)rObj;
            var file = DataUtils.JsString(Get(r, "file"));
            if (file == "choices")
            {
                var choices = Get(data, "choices") as Dictionary<string, object>;
                var cards = Get(Get(choices, "cards"), DataUtils.JsString(Get(r, "kind"))) as List<object>;
                Dictionary<string, object> source = null;
                if (cards != null)
                    foreach (var cRaw in cards)
                        if (cRaw is Dictionary<string, object> cd && Equals(Get(cd, "effectId"), Get(r, "base")))
                        { source = cd; break; }
                var effects = Get(data, "effects") as Dictionary<string, object>;
                if (!(Get(r, "kind") is string kind && (kind == "bounty" || kind == "tactic"))
                    || source == null || Get(effects, DataUtils.JsString(Get(r, "base"))) == null)
                    Fail("PLUGIN_DATA_REFERENCE", Get(r, "id"), "choice needs a bounty/tactic base");
                if (!DataUtils.RecordId(Get(r, "id"), pluginId, "effect_x"))
                    Fail("PLUGIN_RECORD_ID", Get(r, "id"), "namespaced effect id required");
                if (DataUtils.Own(effects, DataUtils.JsString(Get(r, "id"))))
                    Fail("PLUGIN_RECORD_EXISTS", Get(r, "id"), "choice effect already exists");
                var newEffect = DataUtils.MergeData(Get(effects, DataUtils.JsString(Get(r, "base"))),
                    Get(r, "effect") ?? new Dictionary<string, object>());
                newEffect["effectId"] = Get(r, "id");
                effects[DataUtils.JsString(Get(r, "id"))] = newEffect;
                var merged = DataUtils.MergeData(source, Get(r, "set") ?? new Dictionary<string, object>());
                merged["effectId"] = Get(r, "id");
                cards.Add(merged);
                return;
            }

            var isMode = file == "modes";
            var map = isMode
                ? Get(Get(data, "config"), "modes") as Dictionary<string, object>
                : Get(data, file) as Dictionary<string, object>;
            string prefix = null, field = null;
            if (isMode) { prefix = "mode_x"; field = "modeId"; }
            else if (DataUtils.RECORD_MAPS.TryGetValue(file, out var pairObj) && pairObj is List<object> pair)
            { prefix = (string)pair[0]; field = (string)pair[1]; }
            if (string.IsNullOrEmpty(prefix) || map == null
                || !DataUtils.RecordId(Get(r, "id"), pluginId, prefix))
                Fail("PLUGIN_RECORD_ID", Get(r, "id"), "unknown table or invalid namespace");
            if (DataUtils.Own(map, DataUtils.JsString(Get(r, "id"))))
                Fail("PLUGIN_RECORD_EXISTS", Get(r, "id"), "use patches to change existing records");

            object sourceV = Get(r, "base");
            if (sourceV == null) sourceV = Get(r, "special");
            if (sourceV == null) sourceV = Get(Get(r, "value"), "effectRef");
            if (sourceV == null) sourceV = Get(Get(r, "set"), "effectRef");
            if (Truthy(sourceV) && !DataUtils.Own(map, DataUtils.JsString(sourceV)))
                Fail("PLUGIN_DATA_REFERENCE", Get(r, "id"), "base " + DataUtils.JsString(sourceV) + " does not exist");
            if (isMode && (!Truthy(sourceV)
                || DataUtils.JsString(sourceV).StartsWith("mode_x_", StringComparison.Ordinal)))
                Fail("PLUGIN_DATA_REFERENCE", Get(r, "id"), "mode base must be an official mode");
            object changes = Get(r, "set");
            if (changes == null) changes = Get(r, "value");
            if (changes == null) changes = new Dictionary<string, object>(StringComparer.Ordinal);
            if (!(changes is Dictionary<string, object>))
                Fail("PLUGIN_RECORD_TYPE", Get(r, "id"), "record value must be an object");
            var rec = DataUtils.MergeData(Truthy(sourceV)
                ? Get(map, DataUtils.JsString(sourceV)) : new Dictionary<string, object>(), changes);
            rec[field] = Get(r, "id");

            if (isMode)
            {
                rec["base"] = sourceV;
                var schedule = Get(Get(data, "choices"), "schedule") as Dictionary<string, object>;
                if (schedule != null && Truthy(Get(schedule, DataUtils.JsString(sourceV))))
                    schedule[DataUtils.JsString(Get(r, "id"))] = DataUtils.Clone(Get(schedule, DataUtils.JsString(sourceV)));
            }
            if (file == "items" || file == "bands")
            {
                if (!Truthy(sourceV) || Truthy(Get(Get(map, DataUtils.JsString(sourceV)), "effectRef")))
                    Fail("PLUGIN_DATA_REFERENCE", Get(r, "id"),
                        "effectRef/base must name an existing official record");
                rec["effectRef"] = sourceV;
                // [ASSUMED] compact 道具是单条、不合并的记录；成对记录走 add patch。
                if (file == "items")
                {
                    rec["baseId"] = Get(r, "id");
                    rec["goldenId"] = null;
                    rec["isGolden"] = false;
                    rec["upgradeNum"] = 0.0;
                    rec["upgradeChessId"] = null;
                    rec["mergeable"] = false;
                }
            }
            if (file == "enemies")
            {
                var special = Get(r, "special");
                if (Truthy(special) && !Truthy(Get(Get(data, "enemies"), DataUtils.JsString(special))))
                    Fail("PLUGIN_DATA_REFERENCE", Get(r, "id"),
                        "special must name an existing enemy kit record");
                if (Truthy(special) || Truthy(sourceV)) rec["effectRef"] = special ?? sourceV;
                if (Get(rec, "name") == null) rec["name"] = Get(r, "id");
                if (Get(rec, "level") == null) rec["level"] = 0.0;
                if (Get(rec, "rank") == null) rec["rank"] = "NORMAL";
                if (Get(rec, "applyWay") == null) rec["applyWay"] = "MELEE";
                if (Get(rec, "abilities") == null) rec["abilities"] = new List<object>();
                if (Get(rec, "talents") == null)
                    rec["talents"] = KitShared.M("bb", new Dictionary<string, object>(StringComparer.Ordinal),
                        "bbStr", new Dictionary<string, object>(StringComparer.Ordinal));
                if (Get(rec, "skills") == null) rec["skills"] = new List<object>();
                if (Get(rec, "summons") == null) rec["summons"] = new List<object>();
                if (Get(rec, "acTypes") == null) rec["acTypes"] = new List<object>();
                if (Get(rec, "acType") == null) rec["acType"] = null;
                var stats = KitShared.M("maxHp", 1000.0, "atk", 100.0, "def", 0.0, "res", 0.0, "cost", 10.0,
                    "blockCnt", 1.0, "bat", 1.0, "aspd", 100.0, "respawnTime", 70.0, "spRecovery", 1.0,
                    "hpRecoveryPerSec", 0.0, "moveSpeed", 1.0, "tauntLevel", 0.0, "massLevel", 0.0,
                    "deployLimit", 1.0, "deckStack", 0.0,
                    "rangeRadius", 0.0, "lpr", 1.0, "dmgType", "phys", "motion", "WALK",
                    "immunities", new Dictionary<string, object>(StringComparer.Ordinal));
                if (Get(rec, "stats") is Dictionary<string, object> es) Apply(stats, es);
                rec["stats"] = stats;
            }
            if (file == "waves")
            {
                if (Get(rec, "kind") == null) rec["kind"] = "normal";
                if (Get(rec, "solo") == null) rec["solo"] = false;
                if (Get(rec, "branches") == null) rec["branches"] = new Dictionary<string, object>(StringComparer.Ordinal);
                if (Get(rec, "extraRoutes") == null) rec["extraRoutes"] = new List<object>();
                if (Get(rec, "overrides") == null) rec["overrides"] = new Dictionary<string, object>(StringComparer.Ordinal);
                if (Get(rec, "devices") == null) rec["devices"] = new List<object>();
                if (Get(rec, "usedBy") == null) rec["usedBy"] = new List<object>();
                double total = 0;
                if (Get(rec, "spawns") is List<object> spawns)
                    foreach (var sRaw in spawns)
                    {
                        if (Truthy(Get(sRaw, "action")) || Truthy(Get(sRaw, "unharmful"))) continue;
                        var cnt = Get(sRaw, "count");
                        total += cnt is double cd ? cd : double.NaN;
                    }
                rec["totalCount"] = total;
            }
            if (file == "stages")
            {
                if (Get(rec, "name") == null) rec["name"] = Get(r, "id");
                rec["size"] = new List<object> { 19.0, 21.0 };
                if (Get(rec, "weight") == null) rec["weight"] = 50.0;
                if (Get(rec, "active") == null) rec["active"] = true;
                if (Get(rec, "modes") == null) rec["modes"] = new List<object>();
                if (Get(rec, "devices") == null) rec["devices"] = new List<object>();
                if (Get(rec, "mapChars") == null) rec["mapChars"] = new List<object>();
                if (Get(rec, "special") == null) rec["special"] = new Dictionary<string, object>(StringComparer.Ordinal);
                if (Get(rec, "runes") == null) rec["runes"] = new List<object>();
                if (Get(rec, "globalBuffs") == null) rec["globalBuffs"] = new List<object>();
                if (Get(rec, "options") == null) rec["options"] = new Dictionary<string, object>(StringComparer.Ordinal);
                if (Get(rec, "config") == null) rec["config"] = new Dictionary<string, object>(StringComparer.Ordinal);
            }
            map[DataUtils.JsString(Get(r, "id"))] = rec;
        }

        /// <summary>
        /// 纯且原子；compact 干员或一般记录，按声明顺序。validateDsl：sim 的 DSL 校验器（只有 kit 为 { dsl } 的干员需要）。
        /// </summary>
        public static Dictionary<string, object> ExpandRecords(object data, object records,
            string pluginId = null,
            Func<object, Dictionary<string, object>, Dictionary<string, object>> validateDsl = null)
        {
            var problems = DataUtils.JsonProblems(records, "records");
            var recList = records as List<object>;
            if (recList == null)
                problems.Add(Problem("PLUGIN_RECORD_TYPE", "records", "records must be an array"));
            if (string.IsNullOrEmpty(pluginId) || !Manifests.IsPluginId(pluginId))
                problems.Add(Problem("PLUGIN_RECORD_ID", "pluginId", "plugin id required"));
            if (problems.Count > 0) return KitShared.M("data", data, "problems", problems);

            var outData = (Dictionary<string, object>)DataUtils.Clone(data);
            for (int i = 0; i < recList.Count; i++)
            {
                var r = recList[i];
                try
                {
                    var metadata = OperatorMetadataProblems(r, pluginId, outData);
                    if (metadata.Count > 0) { problems.AddRange(metadata); continue; }
                    if (!PluginSkillSpec.MatchesSchema(r, RecordsSchema.RECORD_SCHEMA))
                        Fail("PLUGIN_RECORD_TYPE", "records[" + i + "]", "object required");
                    if (Get(r, "op") is double opv && opv == 1) OperatorRecord(outData, r, pluginId, validateDsl);
                    else GenericRecord(outData, r, pluginId);
                }
                catch (RecordError e) { problems.Add(e.problem); }
                catch (Exception e) { problems.Add(Problem("PLUGIN_RECORD_TYPE", "records[" + i + "]", e.Message)); }
            }
            return KitShared.M("data", problems.Count > 0 ? data : outData, "problems", problems);
        }
    }
}
