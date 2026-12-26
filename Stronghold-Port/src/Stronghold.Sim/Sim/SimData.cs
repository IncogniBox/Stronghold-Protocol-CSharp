// Stronghold.Sim / SimData.cs
//
// 逐行移植自原工程 server/sim/simdata.js（数据访问 + 归一化层）。
// 归一化后的 def 是 Dictionary<string,object>（与原实现的普通对象同形），保证后续 Battle/ai 逐键可读。
// 冻结（freezeDef）在 C# 里没有对应物：原实现靠它让内容层的写入抛错；这里保留函数为空实现并注明。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>战斗层使用的 loadout（skillIndex / moduleId / potential，另带 standIn / diy 通道）。</summary>
    public sealed class BattleLoadout
    {
        public double? skillIndex;
        public string moduleId;
        public double? potential;
        public bool standIn;
        public Dictionary<string, object> diy;

        public BattleLoadout Clone() => (BattleLoadout)MemberwiseClone();
    }

    public static class SimData
    {
        public static object Get(IDictionary<string, object> o, string k) => o != null && o.TryGetValue(k, out var v) ? v : null;
        static bool IsObj(object v) => v is Dictionary<string, object>;
        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>num(v, d)：有限数字 / 数字字符串，否则默认值。</summary>
        public static double Num(object v, double d = 0)
        {
            if (v is double dd) return double.IsNaN(dd) || double.IsInfinity(dd) ? d : dd;
            if (v is int iv) return iv;
            if (v is long lv) return lv;
            if (v is float fv) return fv;
            if (v is string s && s.Trim().Length > 0)
                return double.TryParse(s, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out double r) && !double.IsNaN(r) && !double.IsInfinity(r) ? r : d;
            return d;
        }

        static bool IsInt(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && d == Math.Floor(d);

        /// <summary>把 Arknights 黑板数组（[{key,value,valueStr}]）或普通对象压平成 {key: value}。</summary>
        public static Dictionary<string, object> FlattenBlackboard(object bb)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (bb == null) return outp;
            if (!(bb is List<object> arr))
            {
                if (bb is Dictionary<string, object> dict) foreach (var kv in dict) outp[kv.Key] = kv.Value;
                return outp;
            }
            foreach (var e in arr)
            {
                if (!(e is Dictionary<string, object> ed)) continue;
                var key = Get(ed, "key");
                if (key == null) continue;
                object valueStr = Get(ed, "valueStr");
                bool hasValue = ed.TryGetValue("value", out object value);
                bool useStr = valueStr != null && !(valueStr is string ss && ss.Length == 0)
                    && (!hasValue || value == null || Num(value, 0) == 0);
                // JS 的 `e.value` 缺失时是 undefined（序列化后整条丢掉）；C# 没有 undefined —— 缺失且不用字符串就略掉。
                if (!hasValue && !useStr) continue;
                outp[key as string ?? Convert.ToString(key, System.Globalization.CultureInfo.InvariantCulture)] = useStr ? valueStr : value;
            }
            return outp;
        }

        public static bool IsShopItem(Dictionary<string, object> it)
            => it != null && !Truthy(Get(it, "isGolden")) && !Truthy(Get(it, "hideInShop")) && !Truthy(Get(it, "shopExcluded"))
               && (Get(it, "itemType") as string) == "EQUIP" && IsInt(Get(it, "tier"));

        static List<object> ToArrayOfPairs(object grid)
        {
            if (!(grid is List<object> arr)) return null;
            var outp = new List<object>();
            foreach (var p in arr)
            {
                if (p is List<object> pr && pr.Count >= 2) outp.Add(new List<object> { Num(pr[0]), Num(pr[1]) });
                else if (p is Dictionary<string, object> pd && (pd.ContainsKey("row") || pd.ContainsKey("r")))
                    outp.Add(new List<object> { Num(Get(pd, "row") ?? Get(pd, "r")), Num(Get(pd, "col") ?? Get(pd, "c")) });
            }
            return outp;
        }

        public static string NormDmgType(object v, string fallback = "phys")
        {
            if (v == null) return fallback;
            object first = v is List<object> l && l.Count > 0 ? l[0] : v;
            string s = Convert.ToString(first, System.Globalization.CultureInfo.InvariantCulture).ToUpperInvariant();
            if (s.StartsWith("PHYS", StringComparison.Ordinal)) return "phys";
            if (s.StartsWith("MAG", StringComparison.Ordinal) || s == "ARTS") return "arts";
            if (s == "HEAL" || s == "HEALING") return "heal";
            if (s == "TRUE" || s == "REAL" || s == "PURE") return "true";
            if (s == "NO_DAMAGE" || s == "NONE" || s == "NO") return "none";
            if (s.StartsWith("ELEM", StringComparison.Ordinal)) return "true";
            return fallback;
        }

        public static string NormSpType(object v)
        {
            string s = Convert.ToString(v ?? "", System.Globalization.CultureInfo.InvariantCulture).ToUpperInvariant();
            if (s.Contains("TIME")) return "time";
            if (s.Contains("ATTACK")) return "attack";
            if (s.Contains("DAMAGE") || s.Contains("HURT")) return "hurt";
            return "none";
        }

        public static string NormTriggerRule(object v)
        {
            string s = Convert.ToString(v ?? "DEFAULT", System.Globalization.CultureInfo.InvariantCulture).ToUpperInvariant();
            if (s == "ALWAYS" || s == "SP_FULL") return "SP_FULL";
            if (s.StartsWith("CUSTOM_RANGE", StringComparison.Ordinal)) return "CUSTOM_RANGE";
            return s;
        }

        /// <summary>棋子的技能段；没有技能返回 null。</summary>
        public static Dictionary<string, object> NormalizeSkill(Dictionary<string, object> rec)
        {
            var s = Get(rec, "skill") as Dictionary<string, object>;
            if (s == null) return null;
            var bb = Get(s, "bb") is Dictionary<string, object> bbd
                ? new Dictionary<string, object>(bbd, StringComparer.Ordinal)
                : FlattenBlackboard(Get(s, "blackboard"));
            object trig = Get(s, "trigger") ?? Get(rec, "skillTrigger");
            var trigDict = trig as Dictionary<string, object>;
            string rule = NormTriggerRule(trig is string ts ? ts : Get(trigDict, "rule"));
            string matchedBy = trigDict != null ? Convert.ToString(Get(trigDict, "matchedBy") ?? "", System.Globalization.CultureInfo.InvariantCulture) : "";
            object skillIndex = Get(s, "skillIndex") ?? Get(s, "index");
            string skillType = Convert.ToString(Get(s, "skillType") ?? Get(s, "type") ?? "MANUAL", System.Globalization.CultureInfo.InvariantCulture).ToUpperInvariant();
            if (matchedBy.StartsWith("profession", StringComparison.Ordinal) || matchedBy.StartsWith("subProfession", StringComparison.Ordinal))
            {
                if (skillType != "MANUAL") rule = "DEFAULT";
            }
            var trigGrid = ToArrayOfPairs(
                (trigDict != null ? (Get(trigDict, "customRangeGrid") ?? Get(trigDict, "rangeGrid") ?? Get(trigDict, "grid")) : null)
                ?? Get(rec, "skillTriggerCustomRangeGrid"));
            string skillId = Convert.ToString(Get(s, "skillId") ?? Get(s, "id") ?? "", System.Globalization.CultureInfo.InvariantCulture);
            if (skillId.StartsWith("skcom_withdraw", StringComparison.Ordinal)) return null;
            object durRaw = Get(s, "duration") ?? Get(bb, "duration") ?? 0.0;

            var trigger = new Dictionary<string, object>(StringComparer.Ordinal) { ["rule"] = rule, ["grid"] = trigGrid };
            if (trigDict != null && Get(trigDict, "allies") is bool al && al) trigger["allies"] = true;

            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = Get(s, "skillId") ?? Get(s, "id") ?? "skill",
                ["name"] = Get(s, "name") ?? "",
                ["index"] = skillIndex,
                ["editorActive"] = Get(s, "editorActive"),
                ["skillType"] = skillType,
                ["durationType"] = Convert.ToString(Get(s, "durationType") ?? "NONE", System.Globalization.CultureInfo.InvariantCulture).ToUpperInvariant(),
                ["duration"] = Num(durRaw, 0),
                ["spType"] = NormSpType(Get(s, "spType")),
                ["spCost"] = Math.Max(0, Num(Get(s, "spCost"), 0)),
                ["initSp"] = Math.Max(0, Num(Get(s, "initSp"), 0)),
                ["maxCharges"] = Math.Max(1, Num(Get(s, "maxChargeTime") ?? Get(s, "maxCharges") ?? Get(s, "charges"), 1)),
                ["rangeGrid"] = ToArrayOfPairs(Get(s, "rangeGrid")),
                ["trigger"] = trigger,
                ["kind"] = Get(s, "kind"),
                ["bb"] = bb,
                ["description"] = Get(s, "description") ?? Get(s, "desc") ?? "",
            };
        }

        static Dictionary<string, object> NormStats(Dictionary<string, object> st)
        {
            st = st ?? new Dictionary<string, object>();
            double aspd = Num(Get(st, "attackSpeed") ?? Get(st, "aspd"), 100);
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["maxHp"] = Math.Max(1, Num(Get(st, "maxHp") ?? Get(st, "hp"), 1000)),
                ["atk"] = Math.Max(0, Num(Get(st, "atk"), 0)),
                ["def"] = Math.Max(0, Num(Get(st, "def"), 0)),
                ["res"] = Math.Max(0, Num(Get(st, "magicResistance") ?? Get(st, "res") ?? Get(st, "resistance"), 0)),
                ["aspd"] = aspd == 0 ? 100 : aspd,
                ["bat"] = Math.Max(0.05, Num(Get(st, "baseAttackTime") ?? Get(st, "bat"), 1)),
                ["blockCnt"] = Math.Max(0, Num(Get(st, "blockCnt") ?? Get(st, "block"), 1)),
                ["cost"] = Math.Max(0, Num(Get(st, "cost"), 10)),
                ["respawnTime"] = Math.Max(0, Num(Get(st, "respawnTime") ?? Get(st, "redeploy"), 70)),
                ["spRecovery"] = Num(Get(st, "spRecoveryPerSec") ?? Get(st, "spRecovery"), 1),
                ["tauntLevel"] = Num(Get(st, "tauntLevel") ?? Get(st, "taunt"), 0),
                ["massLevel"] = Num(Get(st, "massLevel") ?? Get(st, "mass"), 0),
                ["hpRecoveryPerSec"] = Num(Get(st, "hpRecoveryPerSec"), 0),
                ["moveSpeed"] = Num(Get(st, "moveSpeed"), 1),
            };
        }

        /// <summary>棋子记录（研究形态或 data/chess.json 形态）→ OpDef。</summary>
        public static Dictionary<string, object> NormalizeChess(Dictionary<string, object> rec)
        {
            object idObj = Get(rec, "chessId") ?? Get(rec, "id");
            string id = Convert.ToString(idObj, System.Globalization.CultureInfo.InvariantCulture);
            bool golden = Truthy(Get(rec, "isGolden")) || Truthy(Get(rec, "golden"))
                || (id != null && id.EndsWith("_b", StringComparison.Ordinal));
            string baseId;
            if (Get(rec, "baseChessId") != null) baseId = Convert.ToString(Get(rec, "baseChessId"), System.Globalization.CultureInfo.InvariantCulture);
            else if (Get(rec, "baseId") != null) baseId = Convert.ToString(Get(rec, "baseId"), System.Globalization.CultureInfo.InvariantCulture);
            else baseId = id != null && id.EndsWith("_b", StringComparison.Ordinal) ? id.Substring(0, id.Length - 2) + "_a" : (id ?? "");

            var skill = NormalizeSkill(rec);
            var talents = new List<object>();
            if (Get(rec, "talents") is List<object> tl)
                foreach (var t in tl)
                {
                    if (!(t is Dictionary<string, object> td)) continue;
                    talents.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["name"] = Get(td, "name") ?? "",
                        ["description"] = Get(td, "description") ?? Get(td, "desc") ?? "",
                        ["bb"] = Get(td, "bb") is Dictionary<string, object> tb ? new Dictionary<string, object>(tb, StringComparer.Ordinal) : FlattenBlackboard(Get(td, "blackboard")),
                        ["bbStr"] = Get(td, "bbStr") is Dictionary<string, object> tbs ? new Dictionary<string, object>(tbs, StringComparer.Ordinal) : new Dictionary<string, object>(StringComparer.Ordinal),
                        ["rangeGrid"] = ToArrayOfPairs(Get(td, "rangeGrid")),
                        ["tokenKey"] = Get(td, "tokenKey") ?? null,
                    });
                }

            var bonds = new List<object>();
            if ((Get(rec, "bondIds") ?? Get(rec, "bonds")) is List<object> bl) foreach (var b in bl) bonds.Add(b);

            object rangeGrid = ToArrayOfPairs(Get(rec, "rangeGrid") ?? Get(Get(rec, "range") as Dictionary<string, object>, "grid"));
            if (rangeGrid == null)
                rangeGrid = new List<object> { new List<object> { 0.0, 0.0 }, new List<object> { 0.0, 1.0 } };

            object traitRaw = Get(rec, "trait");
            string trait = traitRaw is string trs ? trs : Convert.ToString(Get(traitRaw as Dictionary<string, object>, "desc") ?? Get(rec, "traitText") ?? "", System.Globalization.CultureInfo.InvariantCulture);
            object traitBb = Get(rec, "traitBb");
            if (traitBb == null)
            {
                traitBb = traitRaw is Dictionary<string, object> trd
                    ? new Dictionary<string, object>(Get(trd, "bb") as Dictionary<string, object> ?? new Dictionary<string, object>(), StringComparer.Ordinal)
                    : FlattenBlackboard(Get(rec, "traitBlackboard"));
            }

            var assets = Get(rec, "assets") as Dictionary<string, object>;
            var outp = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["type"] = "chess",
                ["id"] = id,
                ["baseId"] = baseId,
                ["golden"] = golden,
                ["name"] = Get(rec, "name") ?? id,
                ["charId"] = Get(rec, "charId"),
                ["tier"] = Num(Get(rec, "tier"), 1),
                ["rarity"] = Num(Get(rec, "rarity"), 4),
                ["profession"] = Convert.ToString(Get(rec, "profession") ?? "WARRIOR", System.Globalization.CultureInfo.InvariantCulture).ToUpperInvariant(),
                ["subProf"] = Get(rec, "subProfessionId") ?? Get(rec, "subProfession") ?? Get(rec, "subProf"),
                ["position"] = Convert.ToString(Get(rec, "position") ?? "MELEE", System.Globalization.CultureInfo.InvariantCulture).ToUpperInvariant(),
                ["bonds"] = bonds,
                ["stats"] = NormStats(Get(rec, "stats") as Dictionary<string, object>),
                ["rangeGrid"] = rangeGrid,
                ["dmgType"] = Truthy(Get(rec, "dmgType")) ? NormDmgType(Get(rec, "dmgType")) : null,
                ["attackKind"] = Get(rec, "attackKind"),
                ["projectile"] = Get(rec, "projectile"),
                ["canHitFly"] = Get(rec, "canHitFly"),
                ["targetPriority"] = Get(rec, "targetPriority"),
                ["splashRadius"] = Get(rec, "splashRadius"),
                ["trait"] = trait,
                ["traitBb"] = traitBb,
                ["immune"] = ImmuneSet(Get(rec, "immunities") ?? Get(rec, "immune")),
                ["skill"] = skill,
                ["talents"] = talents,
                ["tokens"] = Get(rec, "tokens") ?? new List<object>(),
                ["spine"] = Get(assets, "spine") ?? Get(rec, "spine") ?? Get(rec, "charId"),
                ["avatar"] = Get(assets, "avatar") ?? Get(rec, "avatar") ?? Get(rec, "charId"),
                ["raw"] = rec,
            };
            if (Truthy(Get(assets, "voice"))) outp["voice"] = Get(assets, "voice");
            if (Truthy(Get(rec, "standInFor"))) outp["standInFor"] = Get(rec, "standInFor");
            if (Truthy(Get(rec, "diyFor"))) outp["diyFor"] = Get(rec, "diyFor");
            return outp;
        }

        /// <summary>免疫集合：对象 {stun:true} 或数组 ['stun']。</summary>
        public static HashSet<string> ImmuneSet(object v, object extra = null)
        {
            var outp = new HashSet<string>(StringComparer.Ordinal);
            void Add(object k)
            {
                string s = Convert.ToString(k, System.Globalization.CultureInfo.InvariantCulture);
                if (s.EndsWith("Immune", StringComparison.Ordinal)) s = s.Substring(0, s.Length - 6);
                outp.Add(s.ToLowerInvariant());
            }
            if (v is List<object> arr) foreach (var x in arr) Add(x);
            else if (v is Dictionary<string, object> o)
                foreach (var kv in o) if (Truthy(kv.Value)) Add(kv.Key);
            if (extra is List<object> ex) foreach (var x in ex) Add(x);
            return outp;
        }

        static Dictionary<string, object> NormAttackAnim(object a)
        {
            var ad = a as Dictionary<string, object>;
            double dur = Num(Get(ad, "dur"), double.NaN);
            if (!(dur > 0) || double.IsNaN(dur) || double.IsInfinity(dur)) return null;
            object hitObj = Get(ad, "hit");
            double hit = Num(hitObj, double.NaN);
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["dur"] = dur,
                ["hit"] = hitObj != null && !double.IsNaN(hit) && !double.IsInfinity(hit) ? Math.Min(dur, Math.Max(0, hit)) : (object)null,
            };
        }

        /// <summary>敌人记录 → EnemyDef。</summary>
        public static Dictionary<string, object> NormalizeEnemy(string key, Dictionary<string, object> e)
        {
            var st = Get(e, "stats") as Dictionary<string, object> ?? e;
            double range = Num(Get(st, "rangeRadius") ?? Get(st, "range"), 0);
            string applyWay = Convert.ToString(Get(e, "applyWay") ?? Get(st, "applyWay") ?? (range > 0 ? "RANGED" : "MELEE"),
                System.Globalization.CultureInfo.InvariantCulture).ToUpperInvariant();
            string dmgType = NormDmgType(Get(st, "dmgType") ?? Get(e, "dmgType") ?? Get(e, "dmg"), "phys");
            if (applyWay == "NONE") dmgType = "none";
            var immune = ImmuneSet(Get(st, "immunities") ?? Get(e, "immune") ?? Get(e, "immunities"),
                Get(st, "otherImmunities") ?? Get(e, "otherImmunities"));
            var extra = Get(e, "extra") as Dictionary<string, object> ?? new Dictionary<string, object>();
            double aspd = Num(Get(st, "aspd") ?? Get(st, "attackSpeed"), 100);

            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["type"] = "enemy",
                ["id"] = key,
                ["key"] = key,
                ["name"] = Get(e, "name") ?? key,
                ["rank"] = Convert.ToString(Get(e, "rank") ?? "NORMAL", System.Globalization.CultureInfo.InvariantCulture).ToUpperInvariant(),
                ["maxHp"] = Math.Max(1, Num(Get(st, "maxHp") ?? Get(st, "hp"), 1000)),
                ["atk"] = Math.Max(0, Num(Get(st, "atk"), 0)),
                ["def"] = Math.Max(0, Num(Get(st, "def"), 0)),
                ["res"] = Math.Max(0, Num(Get(st, "res") ?? Get(st, "magicResistance"), 0)),
                ["aspd"] = aspd == 0 ? 100 : aspd,
                ["bat"] = Math.Max(0.1, Num(Get(st, "bat") ?? Get(st, "baseAttackTime"), 2)),
                ["rangeRadius"] = range > 0 ? range : 0,
                ["moveSpeed"] = Math.Max(0, Num(Get(st, "moveSpeed") ?? Get(st, "spd"), 1)),
                ["massLevel"] = Num(Get(st, "massLevel") ?? Get(st, "mass"), 1),
                ["lpr"] = Num(Get(st, "lpr") ?? Get(e, "lpr") ?? Get(e, "lifePointReduce"), 1),
                ["motion"] = Convert.ToString(Get(st, "motion") ?? Get(e, "motion") ?? "WALK", System.Globalization.CultureInfo.InvariantCulture).ToUpperInvariant() == "FLY" ? "FLY" : "WALK",
                ["applyWay"] = applyWay,
                ["dmgType"] = dmgType,
                ["immune"] = immune,
                ["tauntLevel"] = Num(Get(st, "tauntLevel") ?? Get(extra, "tauntLevel") ?? Get(e, "tauntLevel"), 0),
                ["blockCnt"] = Math.Max(1, Num(Get(st, "blockCnt") ?? Get(e, "blockCnt") ?? Get(extra, "blockCnt"), 1)),
                ["epResistance"] = Num(Get(st, "elementRes") ?? Get(extra, "epResistance") ?? Get(e, "epResistance"), 0),
                ["epDamageResistance"] = Num(Get(st, "elementDmgRes") ?? Get(extra, "epDamageResistance") ?? Get(e, "epDamageResistance"), 0),
                ["hpRecoveryPerSec"] = Num(Get(st, "hpRecoveryPerSec") ?? Get(extra, "hpRecoveryPerSec") ?? Get(e, "hpRecoveryPerSec"), 0),
                ["notCountInTotal"] = Truthy(Get(e, "notCountInTotal")),
                ["hitArea"] = Body.NormHitArea(Get(e, "hitArea")) is HitArea ha ? (object)new Dictionary<string, object> { ["w"] = ha.w, ["h"] = ha.h, ["dx"] = ha.dx, ["dy"] = ha.dy } : null,
                ["staticBody"] = Truthy(Get(e, "staticBody")),
                ["attackAnim"] = NormAttackAnim(Get(e, "attackAnim")),
                ["attackMoves"] = Truthy(Get(e, "attackMoves")),
                ["tags"] = Get(e, "tags") ?? new List<object>(),
                ["abilities"] = Get(e, "abilities") ?? new List<object>(),
                ["skills"] = Get(e, "skills") ?? new List<object>(),
                ["talent"] = Get(Get(e, "talents") as Dictionary<string, object>, "bb") ?? Get(e, "talent") ?? new Dictionary<string, object>(),
                ["spine"] = Get(e, "spine") ?? key,
                ["avatar"] = Get(e, "iconId") ?? Get(e, "avatar") ?? key,
                ["raw"] = e,
            };
        }

        /// <summary>召唤物记录（可带 owner 变体）→ TokenDef。</summary>
        public static Dictionary<string, object> NormalizeToken(string id, Dictionary<string, object> t0,
            string ownerChessId = null, Dictionary<string, object> variantOverride = null)
        {
            Dictionary<string, object> variant = variantOverride;
            if (variant == null && ownerChessId != null && Get(t0, "variants") is Dictionary<string, object> vv)
                variant = Get(vv, ownerChessId) as Dictionary<string, object>;
            Dictionary<string, object> t;
            if (variant != null)
            {
                t = new Dictionary<string, object>(t0, StringComparer.Ordinal);
                foreach (var kv in variant) t[kv.Key] = kv.Value;
            }
            else t = t0;

            var skill = NormalizeSkill(t);
            object traitRaw = Get(t, "trait");
            string traitText = traitRaw is string tts ? tts : Convert.ToString(Get(traitRaw as Dictionary<string, object>, "desc") ?? "", System.Globalization.CultureInfo.InvariantCulture);
            string desc = Convert.ToString(Get(t, "description") ?? Get(t, "desc") ?? traitText ?? "", System.Globalization.CultureInfo.InvariantCulture);
            var stats = NormStats(Get(t, "stats") as Dictionary<string, object> ?? new Dictionary<string, object>());
            string ak = Truthy(Get(t, "attackKind")) ? Convert.ToString(Get(t, "attackKind"), System.Globalization.CultureInfo.InvariantCulture).ToLowerInvariant() : null;

            object dmgType;
            if (Truthy(Get(t, "dmgType"))) dmgType = NormDmgType(Get(t, "dmgType"));
            else if (System.Text.RegularExpressions.Regex.IsMatch(desc, "法术")) dmgType = "arts";
            else if (System.Text.RegularExpressions.Regex.IsMatch(desc, "真实")) dmgType = "true";
            else if (System.Text.RegularExpressions.Regex.IsMatch(desc, "恢复|治疗")) dmgType = "heal";
            else dmgType = "phys";

            object untargetable = Get(t, "untargetable");
            if (untargetable == null) untargetable = System.Text.RegularExpressions.Regex.IsMatch(desc, "不会受到攻击|不会成为");

            var abnormal = new List<object>();
            if (Get(t0, "abnormal") is List<object> ab)
                foreach (var x in ab) if (x is string) abnormal.Add(x);

            object rangeGrid = ToArrayOfPairs(Get(t, "rangeGrid"));
            if (rangeGrid == null) rangeGrid = new List<object> { new List<object> { 0.0, 0.0 }, new List<object> { 0.0, 1.0 } };

            var talents = new List<object>();
            object tlRaw = Get(t, "talents");
            List<object> tlList = tlRaw is List<object> l0 ? l0
                : (tlRaw is Dictionary<string, object> ? new List<object> { tlRaw } : new List<object>());
            foreach (var x in tlList)
            {
                if (!(x is Dictionary<string, object> xd)) continue;
                talents.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = Get(xd, "name") ?? "",
                    ["description"] = Get(xd, "desc") ?? Get(xd, "description") ?? "",
                    ["bb"] = Get(xd, "bb") is Dictionary<string, object> xb ? new Dictionary<string, object>(xb, StringComparer.Ordinal) : FlattenBlackboard(Get(xd, "blackboard")),
                    ["bbStr"] = Get(xd, "bbStr") is Dictionary<string, object> xs ? new Dictionary<string, object>(xs, StringComparer.Ordinal) : new Dictionary<string, object>(StringComparer.Ordinal),
                    ["rangeGrid"] = ToArrayOfPairs(Get(xd, "rangeGrid")),
                    ["tokenKey"] = Get(xd, "tokenKey") ?? null,
                });
            }

            var outp = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["type"] = "token",
                ["id"] = id,
                ["baseId"] = id,
                ["golden"] = false,
                ["name"] = Get(t, "name") ?? id,
                ["charId"] = id,
                ["tier"] = Num(Get(t, "tier"), 1),
                ["rarity"] = 1.0,
                ["profession"] = Convert.ToString(Get(t, "profession") ?? "TOKEN", System.Globalization.CultureInfo.InvariantCulture).ToUpperInvariant(),
                ["subProf"] = Get(t, "subProfessionId") ?? Get(t, "subProf"),
                ["position"] = Convert.ToString(Get(t, "position") ?? "MELEE", System.Globalization.CultureInfo.InvariantCulture).ToUpperInvariant(),
                ["bonds"] = new List<object>(),
                ["stats"] = stats,
                ["rangeGrid"] = rangeGrid,
                ["dmgType"] = dmgType,
                ["attackKind"] = ak,
                ["projectile"] = Get(t, "projectile"),
                ["canHitFly"] = Get(t, "canHitFly"),
                ["targetPriority"] = Get(t, "targetPriority"),
                ["untargetable"] = untargetable,
                ["abnormal"] = abnormal,
                ["immune"] = ImmuneSet(Get(t, "immunities")),
                ["trait"] = desc,
                ["traitBb"] = traitRaw is Dictionary<string, object> trd
                    ? new Dictionary<string, object>(Get(trd, "bb") as Dictionary<string, object> ?? new Dictionary<string, object>(), StringComparer.Ordinal)
                    : new Dictionary<string, object>(StringComparer.Ordinal),
                ["skill"] = skill,
                ["talents"] = talents,
                ["tokens"] = new List<object>(),
                ["count"] = Num(Get(t, "count"), 1),
                ["sources"] = variant != null && Get(t, "sources") is List<object> src ? new List<object>(src) : null,
                ["spine"] = Get(t, "spine") ?? Get(Get(t, "assets") as Dictionary<string, object>, "spine") ?? id,
                ["avatar"] = Get(t, "avatar") ?? Get(Get(t, "assets") as Dictionary<string, object>, "avatar") ?? id,
                ["raw"] = t0,
            };
            return outp;
        }

        /// <summary>关卡条目 → 仿真用 stage。</summary>
        public static Dictionary<string, object> NormalizeStage(string id, Dictionary<string, object> s)
        {
            if (s == null) return null;
            if (Truthy(Get(s, "_norm"))) return s;
            object rows = Get(s, "rows") ?? Get(s, "grid");
            if (rows == null && Get(s, "rowsTopDown") is List<object> top)
            {
                var rev = new List<object>();
                for (int i = top.Count - 1; i >= 0; i--)
                    rev.Add(System.Text.RegularExpressions.Regex.Replace(Convert.ToString(top[i], System.Globalization.CultureInfo.InvariantCulture), @"^\s*\d+\s*", ""));
                rows = rev;
            }
            var devices = new List<object>();
            if (Get(s, "devices") is List<object> dv)
                foreach (var d in dv)
                {
                    if (!(d is Dictionary<string, object> dd)) continue;
                    object pos = Get(dd, "pos");
                    object posRow = pos is List<object> pl && pl.Count > 0 ? pl[0] : Get(pos as Dictionary<string, object>, "row");
                    object posCol = pos is List<object> pl2 && pl2.Count > 1 ? pl2[1] : Get(pos as Dictionary<string, object>, "col");
                    devices.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["key"] = Get(dd, "key") ?? Get(dd, "id"),
                        ["name"] = Get(dd, "name") ?? Get(dd, "key"),
                        ["row"] = Num(Get(dd, "row") ?? posRow, -1),
                        ["col"] = Num(Get(dd, "col") ?? posCol, -1),
                        ["dir"] = Get(dd, "dir") ?? "UP",
                        ["hidden"] = Truthy(Get(dd, "hidden")),
                        ["active"] = !(Get(dd, "active") is bool act && !act),
                        ["role"] = Get(dd, "role"),
                        ["stats"] = Get(dd, "stats"),
                        ["raw"] = dd,
                    });
                }
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["_norm"] = true,
                ["id"] = Get(s, "id") ?? Get(s, "stageId") ?? id,
                ["name"] = Get(s, "name") ?? id,
                ["rows"] = rows,
                ["legend"] = Get(s, "legend") ?? Get(s, "tiles"),
                ["devices"] = devices,
                ["special"] = Get(s, "special"),
                ["raw"] = s,
            };
        }

        static List<object> PairOf(object v)
        {
            if (v is List<object> a && a.Count >= 2) return new List<object> { Num(a[0]), Num(a[1]) };
            if (v is Dictionary<string, object> o) return new List<object> { Num(Get(o, "row") ?? Get(o, "r")), Num(Get(o, "col") ?? Get(o, "c")) };
            return null;
        }

        /// <summary>路线（研究 {m,s,e,cp} 或数据 {motion,start,end,checkpoints}）→ RouteSpec。</summary>
        public static Dictionary<string, object> NormalizeRoute(Dictionary<string, object> r)
        {
            if (r == null) return null;
            string m = Convert.ToString(Get(r, "motion") ?? Get(r, "m") ?? "W", System.Globalization.CultureInfo.InvariantCulture).ToUpperInvariant();
            string motion = m.StartsWith("F", StringComparison.Ordinal) ? "FLY" : "WALK";
            var start = PairOf(Get(r, "start") ?? Get(r, "s") ?? Get(r, "startPosition"));
            var end = PairOf(Get(r, "end") ?? Get(r, "e") ?? Get(r, "endPosition"));
            var cps = new List<object>();

            if (Get(r, "steps") is List<object> steps && steps.Count > 0)
            {
                foreach (var st in steps)
                {
                    var sd = st as Dictionary<string, object> ?? new Dictionary<string, object>();
                    string t = Convert.ToString(Get(sd, "t") ?? Get(sd, "type") ?? "move", System.Globalization.CultureInfo.InvariantCulture).ToUpperInvariant();
                    cps.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["type"] = NormCpType(t),
                        ["pos"] = PairOf(Get(sd, "p") ?? Get(sd, "pos")) ?? new List<object> { 0.0, 0.0 },
                        ["time"] = Num(Get(sd, "s") ?? Get(sd, "time"), 0),
                    });
                }
                PortalAppear(cps);
                return RouteDict(motion, start, end, cps);
            }

            object cpsRaw = Get(r, "checkpoints") ?? Get(r, "cp") ?? new List<object>();
            if (cpsRaw is List<object> cpsList)
                foreach (var cp in cpsList)
                {
                    if (cp is List<object> ca && ca.Count > 0 && ca[0] is double)
                    {
                        cps.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["type"] = "MOVE",
                            ["pos"] = new List<object> { Num(ca[0]), Num(ca.Count > 1 ? ca[1] : 0.0) },
                            ["time"] = 0.0,
                        });
                    }
                    else if (cp is List<object> cb)
                    {
                        cps.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["type"] = NormCpType(cb.Count > 0 ? cb[0] : null),
                            ["pos"] = new List<object> { Num(cb.Count > 1 ? cb[1] : 0.0), Num(cb.Count > 2 ? cb[2] : 0.0) },
                            ["time"] = Num(cb.Count > 3 ? cb[3] : null, 0),
                        });
                    }
                    else if (cp is Dictionary<string, object> cd)
                    {
                        cps.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["type"] = NormCpType(Get(cd, "type")),
                            ["pos"] = PairOf(Get(cd, "pos") ?? Get(cd, "position") ?? new List<object> { Get(cd, "row"), Get(cd, "col") }) ?? new List<object> { 0.0, 0.0 },
                            ["time"] = Num(Get(cd, "time") ?? Get(cd, "t"), 0),
                        });
                    }
                }
            PortalAppear(cps);
            return RouteDict(motion, start, end, cps);
        }

        static Dictionary<string, object> RouteDict(string motion, List<object> start, List<object> end, List<object> cps)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["motion"] = motion, ["start"] = start, ["end"] = end, ["checkpoints"] = cps,
            };

        /// <summary>传送门：DISAPPEAR → (WAIT…) → MOVE 之间补一个 APPEAR（幂等）。</summary>
        static void PortalAppear(List<object> cps)
        {
            for (int i = 0; i < cps.Count; i++)
            {
                if (!(cps[i] is Dictionary<string, object> ci) || (Get(ci, "type") as string) != "DISAPPEAR") continue;
                int j = i + 1;
                while (j < cps.Count && cps[j] is Dictionary<string, object> cj && (Get(cj, "type") as string) == "WAIT") j++;
                if (j < cps.Count && cps[j] is Dictionary<string, object> cm && (Get(cm, "type") as string) == "MOVE")
                {
                    var pos = Get(cm, "pos") as List<object> ?? new List<object>();
                    cps.Insert(j, new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["type"] = "APPEAR",
                        ["pos"] = new List<object>(pos),
                        ["time"] = 0.0,
                    });
                }
            }
        }

        static string NormCpType(object t)
        {
            string s = Convert.ToString(t ?? "MOVE", System.Globalization.CultureInfo.InvariantCulture).ToUpperInvariant();
            if (s.Contains("DISAPPEAR")) return "DISAPPEAR";
            if (s.Contains("APPEAR")) return "APPEAR";
            if (s.Contains("WAIT")) return "WAIT";
            return "MOVE";
        }

        /// <summary>波次模板 → { routes, spawns, maxPlayTime, overrides, extraRoutes }。</summary>
        public static Dictionary<string, object> SpawnsFromTemplate(Dictionary<string, object> tpl,
            Dictionary<string, object> mods = null, string tag = null)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            var routes = new List<object>();
            var spawns = new List<object>();
            if (tpl == null)
            {
                outp["routes"] = routes; outp["spawns"] = spawns;
                return outp;
            }
            if (Get(tpl, "routes") is List<object> rl)
                foreach (var r in rl) routes.Add(NormalizeRoute(r as Dictionary<string, object>));

            if (Get(tpl, "spawns") is List<object> sl)
            {
                foreach (var s in sl)
                {
                    var sd = s as Dictionary<string, object>;
                    if (sd == null) continue;
                    if (Truthy(Get(sd, "action")) && Convert.ToString(Get(sd, "action"), System.Globalization.CultureInfo.InvariantCulture).ToUpperInvariant() != "SPAWN") continue;
                    object key = Get(sd, "enemyKey") ?? Get(sd, "key");
                    if (!Truthy(key)) continue;
                    var sp = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["time"] = Num(Get(sd, "time") ?? Get(sd, "t"), 0),
                        ["enemyKey"] = key,
                        ["routeIndex"] = Num(Get(sd, "routeIndex") ?? Get(sd, "route"), 0),
                        ["count"] = Math.Max(1, Num(Get(sd, "count") ?? Get(sd, "n"), 1)),
                        ["interval"] = Num(Get(sd, "interval") ?? Get(sd, "int"), 0),
                    };
                    // 原版这几格是 `?? undefined` / 直接取属性：值缺失时属性为 undefined，序列化后整条丢掉。
                    object modsVal = Get(sd, "mods") ?? mods;
                    if (modsVal != null) sp["mods"] = modsVal;
                    object tagVal = Get(sd, "tag") ?? tag;
                    if (tagVal != null) sp["tag"] = tagVal;
                    if (sd.TryGetValue("bounty", out var bountyVal)) sp["bounty"] = bountyVal;
                    if (sd.TryGetValue("sourcePlayerId", out var sourceVal)) sp["sourcePlayerId"] = sourceVal;
                    if (Truthy(Get(sd, "unharmful")) || (sp.TryGetValue("tag", out var tagNow) && (tagNow as string) == "part")) sp["countInTotal"] = false;
                    if (Truthy(Get(sd, "hidden"))) sp["hidden"] = true;
                    if (Get(sd, "group") != null) sp["group"] = Get(sd, "group");
                    spawns.Add(sp);
                }
            }
            else
            {
                double waveT = 0;
                if (Get(tpl, "waves") is List<object> waves)
                    foreach (var w in waves)
                    {
                        var wd = w as Dictionary<string, object> ?? new Dictionary<string, object>();
                        waveT += Num(Get(wd, "preDelay"), 0);
                        double fragT = waveT;
                        double fragEnd = fragT;
                        if (Get(wd, "fragments") is List<object> frags)
                            foreach (var f in frags)
                            {
                                var fd = f as Dictionary<string, object> ?? new Dictionary<string, object>();
                                fragT += Num(Get(fd, "preDelay"), 0);
                                if (Get(fd, "actions") is List<object> acts)
                                    foreach (var a in acts)
                                    {
                                        var ad = a as Dictionary<string, object>;
                                        if (ad == null) continue;
                                        object key = Get(ad, "key") ?? Get(ad, "enemyKey");
                                        string ks = key as string;
                                        if (!Truthy(key) || ks == null || !ks.StartsWith("enemy_", StringComparison.Ordinal)) continue;
                                        double n = Math.Max(1, Num(Get(ad, "n") ?? Get(ad, "count"), 1));
                                        double t0 = fragT + Num(Get(ad, "pre") ?? Get(ad, "preDelay"), 0);
                                        double iv = Num(Get(ad, "int") ?? Get(ad, "interval"), 0);
                                        var line = new Dictionary<string, object>(StringComparer.Ordinal)
                                        {
                                            ["time"] = t0, ["enemyKey"] = key,
                                            ["routeIndex"] = Num(Get(ad, "route") ?? Get(ad, "routeIndex"), 0),
                                            ["count"] = n, ["interval"] = iv,
                                        };
                                        if (mods != null) line["mods"] = mods;
                                        if (tag != null) line["tag"] = tag;
                                        spawns.Add(line);
                                        fragEnd = Math.Max(fragEnd, t0 + iv * (n - 1));
                                    }
                            }
                        waveT = Math.Max(waveT, fragEnd) + Num(Get(wd, "postDelay"), 0);
                    }
            }
            outp["routes"] = routes;
            outp["spawns"] = spawns;
            outp["maxPlayTime"] = Get(tpl, "maxPlayTime") ?? Get(tpl, "timeLimit");
            outp["overrides"] = Get(tpl, "overrides");
            var extra = new List<object>();
            if (Get(tpl, "extraRoutes") is List<object> er)
                foreach (var x in er) extra.Add(NormalizeRoute(x as Dictionary<string, object>));
            outp["extraRoutes"] = extra;
            return outp;
        }

        /// <summary>原实现深冻结 def（内容层写入会抛错）；C# 没有对应机制 —— 保留为空操作。</summary>
        public static Dictionary<string, object> FreezeDef(Dictionary<string, object> d) => d;

        /// <summary>缓存键后缀：非默认 loadout 才有（'' 表示默认）。</summary>
        public static string LoadoutKey(BattleLoadout lo)
        {
            if (lo == null || IsDefaultLoadout(lo)) return "";
            string s = "|s" + JsNum(lo.skillIndex) + "|m" + (lo.moduleId ?? "");
            if (lo.potential.HasValue) s += "|p" + JsNum(lo.potential);
            return s;
        }

        static string LoadoutKeyOf(Loadout lo)
            => lo == null || lo.isDefault ? ""
            : "|s" + JsNum(lo.skillIndex) + "|m" + (lo.moduleId ?? "") + (lo.potentialIsDefault ? "" : "|p" + JsNum(lo.potential));

        static bool IsDefaultLoadout(BattleLoadout lo)
            => !lo.standIn && lo.diy == null && !lo.skillIndex.HasValue && lo.moduleId == null && !lo.potential.HasValue;

        static string JsNum(double? d)
            => d.HasValue ? (d.Value == Math.Floor(d.Value) ? ((long)d.Value).ToString(System.Globalization.CultureInfo.InvariantCulture)
                : d.Value.ToString("R", System.Globalization.CultureInfo.InvariantCulture)) : "";

        // ---- 默认数据源 / 注入 ----

        static Dictionary<string, object> generatedCache;
        static DataSource defaultSource;

        public static bool HasGeneratedData()
            => generatedCache != null && generatedCache.TryGetValue("chess", out var ch) && Unwrap(ch, "chess") is Dictionary<string, object> cd && cd.Count > 0;

        public static DataSource GetDefaultSource()
        {
            if (defaultSource == null) defaultSource = new DataSource(generatedCache ?? new Dictionary<string, object>(), null);
            return defaultSource;
        }

        public static DataSource SetSimData(Dictionary<string, object> data)
        {
            generatedCache = data;
            defaultSource = null;
            return GetDefaultSource();
        }

        public static Dictionary<string, object> GetSimData() => generatedCache;

        public static DataSource ToDataSource(object data)
        {
            if (data == null) return GetDefaultSource();
            if (data is DataSource ds) return ds;
            if (data is Dictionary<string, object> d) return new DataSource(d, GetDefaultSource());
            return GetDefaultSource();
        }

        static object Unwrap(object v, string key)
        {
            if (v is Dictionary<string, object> o && o.Count <= 4 && o.TryGetValue(key, out var inner) && IsObj(inner)) return inner;
            return v;
        }

        static Dictionary<string, object> AsMap(object v, string idKey)
        {
            if (v == null) return null;
            if (v is List<object> arr)
            {
                var m = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var x in arr)
                    if (x is Dictionary<string, object> xd && Get(xd, idKey) != null)
                        m[Convert.ToString(Get(xd, idKey), System.Globalization.CultureInfo.InvariantCulture)] = xd;
                return m;
            }
            return v as Dictionary<string, object>;
        }

        /// <summary>一个数据源：把 id 解析成归一化 def（按 id / loadout 缓存）。</summary>
        public sealed class DataSource : IDiyData
        {
            public readonly Dictionary<string, object> source;
            public readonly Dictionary<string, object> rawChessMap = new Dictionary<string, object>(StringComparer.Ordinal);
            public readonly Dictionary<string, object> rawEnemies = new Dictionary<string, object>(StringComparer.Ordinal);
            public readonly Dictionary<string, object> rawTokens = new Dictionary<string, object>(StringComparer.Ordinal);
            public readonly Dictionary<string, object> rawStages = new Dictionary<string, object>(StringComparer.Ordinal);
            public readonly Dictionary<string, object> rawWaves = new Dictionary<string, object>(StringComparer.Ordinal);
            public readonly Dictionary<string, object> rawBonds = new Dictionary<string, object>(StringComparer.Ordinal);
            public readonly Dictionary<string, object> rawItems = new Dictionary<string, object>(StringComparer.Ordinal);
            public readonly Dictionary<string, object> rawGarrisons = new Dictionary<string, object>(StringComparer.Ordinal);
            public readonly Dictionary<string, object> rawBands = new Dictionary<string, object>(StringComparer.Ordinal);
            public readonly Dictionary<string, object> backups;
            public readonly Dictionary<string, object> effects;
            public readonly DataSource fallback;
            readonly Dictionary<string, Dictionary<string, object>> _chess = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            readonly Dictionary<string, Dictionary<string, object>> _enemy = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            readonly Dictionary<string, Dictionary<string, object>> _token = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            readonly Dictionary<string, Dictionary<string, object>> _stage = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            /// <summary>非 null = 这是 withUnitLoadouts 的逐局视图（id-only 查询按这里的 loadout 解析）。</summary>
            public Dictionary<string, BattleLoadout> viewLoadouts;
            /// <summary>同一 chessId 上互相矛盾的 loadout（视图才有）。</summary>
            public List<string> loadoutConflicts;

            /// <summary>`data.config.version` 是否存在：另一份官方版本的构建（support isVersionData）。</summary>
            public bool IsVersionData
            {
                get
                {
                    if (Get(source, "config") is Dictionary<string, object> cfg && Truthy(Get(cfg, "version"))) return true;
                    return fallback != null && fallback.IsVersionData;
                }
            }

            /// <summary>`data.config`（版本判定 / 模式难度读取）。</summary>
            public Dictionary<string, object> Config
                => Get(source, "config") as Dictionary<string, object> ?? fallback?.Config;

            /// <summary>`isFirstPeriod(data)`：版本数据且 `config.season === 'act1autochess'`。</summary>
            public bool IsFirstPeriod
                => IsVersionData && Get(Config, "season") as string == "act1autochess";

            public DataSource(Dictionary<string, object> raw, DataSource fallback = null)
            {
                source = raw;
                this.fallback = fallback;
                static Dictionary<string, object> MapOf(object v, string key, string idKey)
                    => AsMap(Unwrap(v, key), idKey) ?? new Dictionary<string, object>(StringComparer.Ordinal);
                rawChessMap = MapOf(Get(raw, "chess"), "chess", "chessId");
                rawEnemies = MapOf(Get(raw, "enemies"), "enemies", "key");
                rawTokens = MapOf(Get(raw, "tokens"), "tokens", "tokenId");
                rawStages = MapOf(Get(raw, "stages"), "stages", "id");
                rawWaves = MapOf(Get(raw, "waves"), "waves", "id");
                rawBonds = MapOf(Get(raw, "bonds"), "bonds", "id");
                rawItems = MapOf(Get(raw, "items"), "items", "id");
                rawGarrisons = MapOf(Get(raw, "garrisons"), "garrisons", "id");
                rawBands = MapOf(Get(raw, "bands"), "bands", "id");
                var bk = Get(raw, "backups") as Dictionary<string, object>;
                backups = bk != null && Truthy(Get(bk, "units")) ? bk : null;
                effects = Get(raw, "effects") as Dictionary<string, object>;
                // server/data.js getData()：用原版数据安装一次官方上限快照
                if (raw is Dictionary<string, object> rawTables) OfficialBounds.EnsureFrom(rawTables);
            }

            /// <summary>视图拷贝（withUnitLoadouts）：共享底层表，只多一张 loadout 表。</summary>
            DataSource(DataSource o)
            {
                source = o.source; rawChessMap = o.rawChessMap; rawEnemies = o.rawEnemies; rawTokens = o.rawTokens;
                rawStages = o.rawStages; rawWaves = o.rawWaves; backups = o.backups; effects = o.effects;
                rawBonds = o.rawBonds; rawItems = o.rawItems; rawGarrisons = o.rawGarrisons; rawBands = o.rawBands;
                fallback = o.fallback; _chess = o._chess; _enemy = o._enemy; _token = o._token; _stage = o._stage;
                viewLoadouts = o.viewLoadouts; loadoutConflicts = o.loadoutConflicts;
            }

            /// <summary>是否 withUnitLoadouts 的逐局视图。</summary>
            public static bool IsLoadoutView(DataSource ds) => ds != null && ds.viewLoadouts != null;

            /// <summary>
            /// 逐局 loadout 视图（simdata.js withUnitLoadouts）：spec players 里每个干员的 skillIndex / moduleId / standIn /
            /// diy / potential 记成一张 id → loadout 表，id-only 查询（loadout == null）改用表里的那一份。没有任何 entry
            /// 带 loadout 时原样返回（干净对局的字节不变）。
            /// </summary>
            public static DataSource WithUnitLoadouts(DataSource ds, IEnumerable<Dictionary<string, object>> players)
            {
                if (ds == null || ds.viewLoadouts != null) return ds;
                var map = new Dictionary<string, BattleLoadout>(StringComparer.Ordinal);
                var conflicts = new List<string>();
                var conflictSet = new HashSet<string>(StringComparer.Ordinal);
                bool any = false;
                foreach (var p in players ?? Array.Empty<Dictionary<string, object>>())
                {
                    if (!(Get(p, "units") is List<object> units)) continue;
                    foreach (var x in units)
                    {
                        if (!(x is Dictionary<string, object> u)) continue;
                        if (Get(u, "kind") as string == "token") continue;
                        if (!(Get(u, "chessId") is string chessId)) continue;
                        var diy = Get(u, "diy") as Dictionary<string, object>;
                        bool standIn = Truthy(Get(u, "standIn"));
                        double? pot = null;
                        if (!standIn && Get(u, "potential") is double pd && Potential.IsPotential(pd)) pot = pd;
                        bool hasSkill = Get(u, "skillIndex") != null;
                        bool hasModule = Get(u, "moduleId") != null;
                        if (hasSkill || hasModule || standIn || diy != null || pot != null) any = true;
                        var lo = new BattleLoadout
                        {
                            skillIndex = Get(u, "skillIndex") is double skd ? skd : (double?)null,
                            moduleId = Get(u, "moduleId") as string,
                            standIn = standIn, diy = diy, potential = pot,
                        };
                        if (!map.TryGetValue(chessId, out var prev)) map[chessId] = lo;
                        else if (!SameLoadout(prev, lo) && conflictSet.Add(chessId)) conflicts.Add(chessId);
                    }
                }
                if (!any) return ds;
                return new DataSource(ds) { viewLoadouts = map, loadoutConflicts = conflicts };
            }

            /// <summary>两个 loadout 是否相同（JS 逐字段 + JSON.stringify(diy) 的口径）。</summary>
            static bool SameLoadout(BattleLoadout a, BattleLoadout b)
            {
                if (a.skillIndex != b.skillIndex) return false;
                if (!string.Equals(a.moduleId, b.moduleId, StringComparison.Ordinal)) return false;
                if (a.standIn != b.standIn) return false;
                if (a.potential != b.potential) return false;
                return DeepEqual(a.diy, b.diy);
            }

            static bool DeepEqual(object a, object b)
            {
                if (a == null || b == null) return a == null && b == null;
                if (a is Dictionary<string, object> da && b is Dictionary<string, object> db)
                {
                    if (da.Count != db.Count) return false;
                    foreach (var kv in da)
                        if (!db.TryGetValue(kv.Key, out var ov) || !DeepEqual(kv.Value, ov)) return false;
                    return true;
                }
                if (a is List<object> la && b is List<object> lb)
                {
                    if (la.Count != lb.Count) return false;
                    for (int i = 0; i < la.Count; i++) if (!DeepEqual(la[i], lb[i])) return false;
                    return true;
                }
                if (a is double x && b is double y) return x.Equals(y);
                return a.Equals(b);
            }

            // IDiyData（shared/diy.js 的 data 通道）
            public Dictionary<string, object> RawChess(string id) => id != null && rawChessMap.TryGetValue(id, out var v) ? v as Dictionary<string, object> : null;
            public Dictionary<string, object> RawBackups() => backups ?? fallback?.RawBackups();

            public Dictionary<string, object> RawEnemy(string key)
            {
                if (key == null) return fallback?.RawEnemy(key);
                if (rawEnemies.TryGetValue(key, out var a) && a != null) return a as Dictionary<string, object>;
                if (rawEnemies.TryGetValue("enemy_" + key, out var b) && b != null) return b as Dictionary<string, object>;
                string stripped = key.StartsWith("enemy_", StringComparison.Ordinal) ? key.Substring(6) : key;
                if (rawEnemies.TryGetValue(stripped, out var c) && c != null) return c as Dictionary<string, object>;
                return fallback?.RawEnemy(key);
            }

            public Dictionary<string, object> RawToken(string id)
            {
                if (id != null && rawTokens.TryGetValue(id, out var v) && v != null) return v as Dictionary<string, object>;
                var f = fallback?.RawToken(id);
                if (f != null) return f;
                var bk = RawBackups();
                var tk = Get(bk, "tokens") as Dictionary<string, object>;
                return id != null && tk != null && tk.TryGetValue(id, out var tv) ? tv as Dictionary<string, object> : null;
            }

            public Dictionary<string, object> RawStage(string id) => id != null && rawStages.TryGetValue(id, out var v) ? v as Dictionary<string, object> : fallback?.RawStage(id);
            public Dictionary<string, object> RawWave(string id) => id != null && rawWaves.TryGetValue(id, out var v) ? v as Dictionary<string, object> : fallback?.RawWave(id);

            public Dictionary<string, object> RawBond(string id)
                => id != null && rawBonds.TryGetValue(id, out var v) && v != null ? v as Dictionary<string, object> : fallback?.RawBond(id);
            public Dictionary<string, object> RawItem(string id)
                => id != null && rawItems.TryGetValue(id, out var v) && v != null ? v as Dictionary<string, object> : fallback?.RawItem(id);
            public Dictionary<string, object> RawGarrison(string id)
                => id != null && rawGarrisons.TryGetValue(id, out var v) && v != null ? v as Dictionary<string, object> : fallback?.RawGarrison(id);
            public Dictionary<string, object> RawBand(string id)
                => id != null && rawBands.TryGetValue(id, out var v) && v != null ? v as Dictionary<string, object> : fallback?.RawBand(id);
            public List<string> BondIds()
            {
                var s = new List<string>(rawBonds.Keys);
                if (fallback != null) foreach (var k in fallback.BondIds()) if (!s.Contains(k)) s.Add(k);
                return s;
            }

            public Dictionary<string, object> RawEffect(string id)
            {
                if (id != null && effects != null && effects.TryGetValue(id, out var own) && Truthy(own)) return own as Dictionary<string, object>;
                var f = fallback?.RawEffect(id);
                if (f != null) return f;
                var fx = Get(generatedCache, "effects") as Dictionary<string, object>;
                return id != null && fx != null && fx.TryGetValue(id, out var gv) ? gv as Dictionary<string, object> : null;
            }

            public (double atk, double def, double hp)? CultivateMul(double cultivate)
                => Potential.CultivateMul(id => RawEffect(id), cultivate);

            public Dictionary<string, object> GetChess(string id, BattleLoadout loadout = null)
            {
                if (viewLoadouts != null && loadout == null && id != null && viewLoadouts.TryGetValue(id, out var vlo)) loadout = vlo;
                if (loadout != null && loadout.diy != null) return GetDiy(id, loadout.diy, loadout.potential);
                if (loadout != null && loadout.standIn)
                {
                    var sd = GetStandIn(id);
                    if (sd != null) return sd;
                }
                if (loadout == null && _chess.TryGetValue(id, out var cached)) return cached;

                var r = RawChess(id);
                var lo = r != null ? LoadoutRecord.Resolve(r, ToLoadoutDict(loadout)) : null;
                string key = id + LoadoutKeyOf(lo);
                if (_chess.TryGetValue(key, out var cached2)) return cached2;

                Dictionary<string, object> d = null;
                if (r != null)
                {
                    var rec = LoadoutRecord.Apply(r, lo);
                    var merged = new Dictionary<string, object>(rec, StringComparer.Ordinal) { ["chessId"] = id };
                    d = NormalizeChess(merged);
                    d["loadout"] = LoadoutDict(lo);
                    FreezeDef(d);
                }
                _chess[key] = d;
                return d;
            }

            static Dictionary<string, object> ToLoadoutDict(BattleLoadout lo)
            {
                if (lo == null) return null;
                var d = new Dictionary<string, object>(StringComparer.Ordinal);
                if (lo.skillIndex.HasValue) d["skillIndex"] = lo.skillIndex.Value;
                if (lo.moduleId != null) d["moduleId"] = lo.moduleId;
                if (lo.potential.HasValue) d["potential"] = lo.potential.Value;
                if (lo.standIn) d["standIn"] = true;
                if (lo.diy != null) d["diy"] = lo.diy;
                return d;
            }

            static BattleLoadout FromLoadout(Loadout lo)
            {
                if (lo == null) return null;
                return new BattleLoadout
                {
                    skillIndex = lo.skillIndex,
                    moduleId = lo.moduleId,
                    potential = lo.potentialIsDefault ? (double?)null : lo.potential,
                };
            }

            static Dictionary<string, object> LoadoutDict(Loadout lo)
            {
                if (lo == null) return null;
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["skillIndex"] = lo.skillIndex.HasValue ? (object)lo.skillIndex.Value : null,
                    ["moduleId"] = lo.moduleId,
                    ["potential"] = lo.potential,
                    ["skillIsDefault"] = lo.skillIsDefault,
                    ["moduleIsDefault"] = lo.moduleIsDefault,
                    ["potentialIsDefault"] = lo.potentialIsDefault,
                    ["isDefault"] = lo.isDefault,
                };
            }

            /// <summary>补位 def：standInRecord + 归一化；def.loadout = 解析结果 + standIn:true。</summary>
            public Dictionary<string, object> GetStandIn(string id)
            {
                string key = id + "|standIn";
                if (_chess.TryGetValue(key, out var cached)) return cached;
                var r = RawChess(id);
                var rec = r != null ? StandIn.StandInRecord(r, RawBackups()) : null;
                Dictionary<string, object> d = null;
                if (rec != null)
                {
                    var merged = new Dictionary<string, object>(rec, StringComparer.Ordinal) { ["chessId"] = id };
                    d = NormalizeChess(merged);
                    var lo = LoadoutRecord.Resolve(rec, null);
                    var ld = LoadoutDict(lo);
                    ld["standIn"] = true;
                    d["loadout"] = ld;
                    FreezeDef(d);
                }
                _chess[key] = d;
                return d;
            }

            /// <summary>自选 def：diyRecordOf + 归一化；非法选择 / 数据缺失返回 null。</summary>
            public Dictionary<string, object> GetDiy(string id, Dictionary<string, object> pick, double? potential = null)
            {
                double pot = potential.HasValue && Potential.IsPotential(potential.Value) ? potential.Value : Potential.POTENTIAL_DEFAULT;
                string key = id + "|diy|" + (Json.Str(Get(pick, "charId")) ?? "") + "|" + JsNum(Get(pick, "skillIndex") is double si ? si : (double?)null)
                    + "|" + (Json.Str(Get(pick, "uniEquipId")) ?? "") + "|p" + JsNum(pot);
                if (_chess.TryGetValue(key, out var cached)) return cached;
                var r = RawChess(id);
                var rec = r != null && Truthy(Get(r, "isDiy")) ? Diy.DiyRecordOf(r, pick, this, pot) : null;
                Dictionary<string, object> d = null;
                if (rec != null)
                {
                    var merged = new Dictionary<string, object>(rec, StringComparer.Ordinal) { ["chessId"] = id };
                    d = NormalizeChess(merged);
                    double own = Truthy(Get(rec, "diyProto")) ? Potential.POTENTIAL_DEFAULT : pot;
                    var lo = LoadoutRecord.Resolve(rec, null);
                    var ld = LoadoutDict(lo);
                    ld["potential"] = own;
                    ld["potentialIsDefault"] = own == Potential.POTENTIAL_DEFAULT;
                    ld["diy"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["charId"] = Get(rec, "charId"),
                        ["skillIndex"] = Get(Get(rec, "skill") as Dictionary<string, object>, "index"),
                        ["uniEquipId"] = Get(Get(rec, "module") as Dictionary<string, object>, "id"),
                    };
                    d["loadout"] = ld;
                    d["tokenOwner"] = Diy.DiyTokenOwner(Get(rec, "charId") as string, Get(rec, "status") as Dictionary<string, object>);
                    FreezeDef(d);
                }
                _chess[key] = d;
                return d;
            }

            public Dictionary<string, object> GetEnemy(string key)
            {
                if (key == null) return null;
                if (_enemy.TryGetValue(key, out var cached)) return cached;
                var r = RawEnemy(key);
                string k = key != null && key.StartsWith("enemy_", StringComparison.Ordinal) ? key : "enemy_" + key;
                var d = r != null ? FreezeDef(NormalizeEnemy(k, r)) : null;
                _enemy[key] = d;
                return d;
            }

            /// <summary>召唤物 def（owner 变体 + 技能/模组变体）。</summary>
            public Dictionary<string, object> GetToken(string id, string ownerChessId = null, BattleLoadout ownerLoadout = null)
            {
                if (viewLoadouts != null && ownerLoadout == null && ownerChessId != null && viewLoadouts.TryGetValue(ownerChessId, out var vlo)) ownerLoadout = vlo;
                if (ownerChessId != null && ownerLoadout != null && ownerLoadout.diy != null)
                    return GetDiyToken(id, ownerChessId, ownerLoadout.diy, ownerLoadout.potential);
                var olo = ownerChessId != null && ownerLoadout != null ? LoadoutRecord.Resolve(RawChess(ownerChessId), ToLoadoutDict(ownerLoadout)) : null;
                string owner = ownerChessId;
                var ck = id + "|" + (owner ?? "") + LoadoutKeyOf(olo);
                if (_token.TryGetValue(ck, out var cached)) return cached;

                var r = RawToken(id);
                if (r != null && ownerChessId != null && Get(r, "variants") == null)
                {
                    var byOwner = Get(Get(r, "byOwner") as Dictionary<string, object>, ownerChessId)
                        ?? Get(Get(r, "statsByOwner") as Dictionary<string, object>, ownerChessId) as Dictionary<string, object>;
                    if (byOwner is Dictionary<string, object> bo)
                    {
                        var merged = new Dictionary<string, object>(r, StringComparer.Ordinal);
                        if (Get(bo, "stats") != null) foreach (var kv in bo) merged[kv.Key] = kv.Value;
                        else merged["stats"] = bo;
                        r = merged;
                    }
                    else if (Get(Get(r, "statsByOwner") as Dictionary<string, object>, ownerChessId) is Dictionary<string, object> sbo)
                        r = new Dictionary<string, object>(r, StringComparer.Ordinal) { ["stats"] = sbo };
                }
                if (r == null && ownerChessId != null)
                {
                    var ownerRec = RawChess(ownerChessId);
                    if (Get(ownerRec, "tokens") is List<object> tl)
                        foreach (var x in tl)
                            if (x is Dictionary<string, object> xd && (Get(xd, "tokenId") ?? Get(xd, "id") as object) is object tid && Convert.ToString(tid, System.Globalization.CultureInfo.InvariantCulture) == id)
                            { r = xd; break; }
                }
                var variants = Get(r, "variants") as Dictionary<string, object>;
                if (r != null && variants != null && owner != null && !variants.ContainsKey(owner))
                {
                    string alt = owner.EndsWith("_b", StringComparison.Ordinal) ? owner.Substring(0, owner.Length - 2) + "_a" : owner;
                    owner = variants.ContainsKey(alt) ? alt : null;
                }
                if (r != null && variants != null && owner == null && variants.Count > 0)
                    foreach (var kv in variants) { owner = kv.Key; break; }

                Dictionary<string, object> variant = r != null && variants != null && owner != null && variants.TryGetValue(owner, out var vv)
                    ? vv as Dictionary<string, object> : null;
                if (variant != null && olo != null && !olo.potentialIsDefault)
                    variant = Potential.AtPotential(variant, olo.potential);
                if (variant != null && olo != null && !olo.isDefault)
                {
                    var bySkill = Get(variant, "bySkill") as Dictionary<string, object>;
                    if (!olo.skillIsDefault && bySkill != null && olo.skillIndex.HasValue
                        && bySkill.TryGetValue(JsNum(olo.skillIndex), out var bs) && bs is Dictionary<string, object> bsd)
                    {
                        var nm = new Dictionary<string, object>(variant, StringComparer.Ordinal);
                        foreach (var kv in bsd) nm[kv.Key] = kv.Value;
                        variant = nm;
                    }
                    var byModule = Get(variant, "byModule") as Dictionary<string, object>;
                    if (!olo.moduleIsDefault && byModule != null && olo.moduleId != null
                        && byModule.TryGetValue(olo.moduleId, out var bm) && bm is Dictionary<string, object> bmd)
                    {
                        var nm = new Dictionary<string, object>(variant, StringComparer.Ordinal);
                        foreach (var kv in bmd) nm[kv.Key] = kv.Value;
                        variant = nm;
                    }
                }
                var d = r != null ? FreezeDef(NormalizeToken(id, r, owner, variant)) : null;
                _token[ck] = d;
                return d;
            }

            /// <summary>自选棋子召唤物的 def（owner 变体 = charId@statusKey）。</summary>
            public Dictionary<string, object> GetDiyToken(string id, string slotId, Dictionary<string, object> pick, double? potential = null)
            {
                var slot = RawChess(slotId);
                string owner = slot != null && Get(pick, "charId") is string cid
                    ? Diy.DiyTokenOwner(cid, Get(slot, "status") as Dictionary<string, object>) : null;
                double pot = potential.HasValue && Potential.IsPotential(potential.Value) ? potential.Value : Potential.POTENTIAL_DEFAULT;
                string ck = id + "|diy|" + (owner ?? "") + "|" + JsNum(Get(pick, "skillIndex") is double si ? si : (double?)null)
                    + "|" + (Get(pick, "uniEquipId") as string ?? "") + "|p" + JsNum(pot);
                if (_token.TryGetValue(ck, out var cached)) return cached;
                var r = RawToken(id);
                Dictionary<string, object> variant = r != null && Get(r, "variants") is Dictionary<string, object> vv && owner != null
                    && vv.TryGetValue(owner, out var v0) ? v0 as Dictionary<string, object> : null;
                if (variant != null) variant = Potential.AtPotential(variant, pot);
                if (variant != null)
                {
                    if (IsInt(Get(pick, "skillIndex")) && Get(variant, "bySkill") is Dictionary<string, object> bs
                        && bs.TryGetValue(JsNum(Num(Get(pick, "skillIndex"))), out var bsv) && bsv is Dictionary<string, object> bsd)
                    {
                        var nm = new Dictionary<string, object>(variant, StringComparer.Ordinal);
                        foreach (var kv in bsd) nm[kv.Key] = kv.Value;
                        variant = nm;
                    }
                    if (Get(pick, "uniEquipId") is string mid && Get(variant, "byModule") is Dictionary<string, object> bm
                        && bm.TryGetValue(mid, out var bmv) && bmv is Dictionary<string, object> bmd)
                    {
                        var nm = new Dictionary<string, object>(variant, StringComparer.Ordinal);
                        foreach (var kv in bmd) nm[kv.Key] = kv.Value;
                        variant = nm;
                    }
                }
                var d = r != null ? FreezeDef(NormalizeToken(id, r, owner, variant)) : null;
                _token[ck] = d;
                return d;
            }

            public Dictionary<string, object> GetStage(string id)
            {
                if (_stage.TryGetValue(id, out var cached)) return cached;
                var d = NormalizeStage(id, RawStage(id));
                _stage[id] = d;
                return d;
            }

            public Dictionary<string, object> GetWave(string id) => RawWave(id);

            public List<string> ChessIds()
            {
                var s = new HashSet<string>(rawChessMap.Keys, StringComparer.Ordinal);
                if (fallback != null) foreach (var k in fallback.ChessIds()) s.Add(k);
                return s.ToList();
            }
            public List<string> StageIds()
            {
                var s = new HashSet<string>(rawStages.Keys, StringComparer.Ordinal);
                if (fallback != null) foreach (var k in fallback.StageIds()) s.Add(k);
                return s.ToList();
            }
            public List<string> WaveIds()
            {
                var s = new HashSet<string>(rawWaves.Keys, StringComparer.Ordinal);
                if (fallback != null) foreach (var k in fallback.WaveIds()) s.Add(k);
                return s.ToList();
            }
        }
    }
}
