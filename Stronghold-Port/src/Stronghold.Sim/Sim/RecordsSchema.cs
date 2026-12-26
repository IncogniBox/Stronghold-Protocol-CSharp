// Stronghold.Sim / RecordsSchema.cs
//
// 逐行移植自原工程 shared/plugins/recordsSchema.js：P1b 紧凑记录的 JSON Schema（纯数据）。
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class RecordsSchema
    {
        static List<object> L(params object[] xs) => new List<object>(xs);

        static readonly Dictionary<string, object> STR = KitShared.M("type", "string", "minLength", 1.0);
        static readonly Dictionary<string, object> OBJ = KitShared.M("type", "object");
        static readonly Dictionary<string, object> IDS = KitShared.M("type", "array", "items", STR);
        static readonly Dictionary<string, object> ASSET_ID = KitShared.M(
            "type", "string", "minLength", 1.0, "maxLength", 128.0, "pattern", "^[A-Za-z0-9_-]+$");

        static readonly Dictionary<string, object> FORM = KitShared.M(
            "type", "object", "required", L("stats", "rangeGrid"),
            "properties", KitShared.M("stats", OBJ, "rangeGrid", PluginSkillSpec.GRID_SCHEMA,
                "skills", KitShared.M("type", "array")),
            "additionalProperties", true);

        static Dictionary<string, object> ArtProperties()
        {
            var p = new Dictionary<string, object>(System.StringComparer.Ordinal);
            foreach (var k in new[] { "avatar", "portrait", "spine", "voice", "skillIcon", "subProfIcon" })
            {
                p[k] = ASSET_ID;
                p[k + "Golden"] = ASSET_ID;
            }
            return p;
        }

        public static readonly Dictionary<string, object> OPERATOR_ART_SCHEMA = KitShared.M(
            "type", "object", "minProperties", 1.0, "additionalProperties", false,
            "properties", KitShared.M(
                "ref", ASSET_ID,
                "assets", KitShared.M("type", "object", "minProperties", 1.0, "additionalProperties", false,
                    "properties", ArtProperties())));

        public static readonly Dictionary<string, object> OPERATOR_ORIGIN_SCHEMA = KitShared.M(
            "type", "object", "minProperties", 1.0, "additionalProperties", false,
            "properties", KitShared.M("chessId", ASSET_ID, "charId", ASSET_ID));

        static readonly Dictionary<string, object> OP_BRANCH = KitShared.M(
            "type", "object",
            "required", L("op", "charId", "name", "profession", "subProfessionId", "position", "rarity", "as",
                "forms", "skills"),
            "additionalProperties", false,
            "properties", KitShared.M(
                "op", KitShared.M("enum", L(1.0)),
                "charId", KitShared.M("type", "string", "minLength", 1.0, "maxLength", 64.0,
                    "pattern", "^char_x_[A-Za-z0-9_-]+$"),
                "name", STR,
                "appellation", STR,
                "profession", KitShared.M("enum", L("PIONEER", "WARRIOR", "TANK", "SNIPER", "CASTER", "MEDIC",
                    "SUPPORT", "SPECIAL")),
                "subProfessionId", STR,
                "subProfessionName", KitShared.M("type", "string"),
                "position", KitShared.M("enum", L("MELEE", "RANGED")),
                "rarity", KitShared.M("type", "integer", "minimum", 1.0, "maximum", 6.0),
                "as", KitShared.M("enum", L("chess", "diy", "both")),
                "forms", KitShared.M("type", "object", "required", L("normal", "elite"),
                    "properties", KitShared.M("normal", FORM, "elite", FORM), "additionalProperties", false),
                "skills", KitShared.M("type", "array", "minItems", 1.0, "maxItems", 10.0,
                    "items", KitShared.M("type", "object", "required", L("skillId", "default"),
                        "properties", KitShared.M("skillId", STR, "default", KitShared.M("type", "boolean"),
                            "skillSpec", PluginSkillSpec.SKILL_SPEC_SCHEMA),
                        "additionalProperties", true)),
                "chess", KitShared.M("type", "object", "required", L("tier", "bonds"),
                    "properties", KitShared.M(
                        "tier", KitShared.M("type", "integer", "minimum", 1.0, "maximum", 6.0),
                        "bonds", KitShared.M("type", "array", "items", STR, "minItems", 1.0),
                        "hidden", KitShared.M("type", "boolean"),
                        "ids", KitShared.M("type", "object", "required", L("normal", "elite"),
                            "additionalProperties", false,
                            "properties", KitShared.M("normal", STR, "elite", STR))),
                    "additionalProperties", true),
                "kit", KitShared.M("anyOf", L(
                    KitShared.M("enum", L("generic")),
                    KitShared.M("type", "object", "required", L("ref"), "properties", KitShared.M("ref", STR),
                        "additionalProperties", false),
                    KitShared.M("type", "object", "required", L("spec"),
                        "properties", KitShared.M("spec", KitShared.M("anyOf", L(STR, PluginSkillSpec.SKILL_SPEC_SCHEMA))),
                        "additionalProperties", false),
                    KitShared.M("type", "object", "required", L("dsl"),
                        "properties", KitShared.M("dsl", KitShared.M("$ref", "dsl.schema.json")),
                        "additionalProperties", false))),
                "talentMods", PluginSkillSpec.MODS_SCHEMA,
                "talents", KitShared.M("type", "array", "items", OBJ),
                "trait", OBJ,
                "origin", OPERATOR_ORIGIN_SCHEMA,
                "art", OPERATOR_ART_SCHEMA,
                "nationId", KitShared.M("anyOf", L(STR, KitShared.M("type", "null"))),
                "powers", IDS,
                "dmgType", STR,
                "attackKind", STR,
                "projectile", STR,
                "canHitFly", KitShared.M("type", "boolean"),
                "targetPriority", STR));

        static readonly Dictionary<string, object> FILE_BRANCH = KitShared.M(
            "type", "object", "required", L("file", "id"), "additionalProperties", false,
            "properties", KitShared.M(
                "file", KitShared.M("enum", L("enemies", "waves", "stages", "modes", "items", "bands", "garrisons",
                    "effects", "choices", "tokens")),
                "id", KitShared.M("type", "string", "minLength", 1.0, "maxLength", 64.0,
                    "pattern", "^[A-Za-z0-9_-]+$"),
                "base", STR, "set", OBJ, "value", OBJ, "special", STR,
                "kind", KitShared.M("enum", L("bounty", "tactic")),
                "effect", OBJ));

        public static readonly Dictionary<string, object> RECORD_SCHEMA = KitShared.M(
            "anyOf", L(OP_BRANCH, FILE_BRANCH));

        public static readonly Dictionary<string, object> RECORDS_SCHEMA = KitShared.M(
            "$schema", "http://json-schema.org/draft-07/schema#",
            "title", "P1b compact records",
            "anyOf", L(
                RECORD_SCHEMA,
                KitShared.M("type", "array", "items", RECORD_SCHEMA),
                KitShared.M("type", "object", "required", L("records", "entries"), "additionalProperties", false,
                    "properties", KitShared.M(
                        "records", KitShared.M("enum", L(1.0)),
                        "entries", KitShared.M("type", "array", "items", RECORD_SCHEMA)))));
    }
}
