// Stronghold.Sim.Parity / LoadoutModelParity.cs
//
// public/js/ui/loadoutModel.js（干员调配页纯逻辑）的对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareUiLoadoutModel(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var chess = FromJson(spec.GetProperty("chess")) as Dictionary<string, object>;
            var entriesSrc = FromJson(spec.GetProperty("entries")) as Dictionary<string, object>;
            var opsSrc = FromJson(spec.GetProperty("ops")) as Dictionary<string, object>;
            Dictionary<string, object> Dc(params object[] kv) => KitShared.M(kv);

            Dictionary<string, object> C(string id) => id != null && chess.TryGetValue(id, out var v) ? v as Dictionary<string, object> : null;
            Dictionary<string, object> Gd(string id)
            {
                var b = C(id);
                var gid = b != null ? KitShared.Get(b, "goldenId") as string : null;
                return gid != null ? C(gid) : null;
            }
            Dictionary<string, object> Ent(string name) => entriesSrc.TryGetValue(name, out var v) ? v as Dictionary<string, object> : null;
            Dictionary<string, object> Op(string name) => opsSrc.TryGetValue(name, out var v) ? v as Dictionary<string, object> : null;
            Func<string, bool> IsOp = id => id == "u_a" || id == "u_b" || id == "u_c";
            Func<string, bool> Changes = id => id != "u_c";
            Func<string, Dictionary<string, object>> GetBond = id =>
                id == "b1" ? (Dictionary<string, object>)KitShared.M("name", "盟约甲")
                : id == "b2" ? (Dictionary<string, object>)KitShared.M("name", "盟约乙") : null;

            var list = chess.Values.Select(x => (object)x).ToList();
            var roster = LoadoutModel.RosterOf(list);

            var parseStored = spec.GetProperty("stored").EnumerateArray()
                .Select(x => (object)LoadoutModel.ParseStored(FromJson(x))).ToList();
            var parseStoredOps = spec.GetProperty("storedOps").EnumerateArray()
                .Select(x => (object)LoadoutModel.ParseStoredOps(FromJson(x))).ToList();
            var toStored = new List<object>
            {
                LoadoutModel.ToStored(Ent("e2")), LoadoutModel.ToStored(null), LoadoutModel.ToStored(Ent("e2"), Op("o2")),
            };
            var opsOf = new List<object>();
            foreach (var idEl in spec.GetProperty("opsOfIds").EnumerateArray())
            {
                var id = idEl.ValueKind == JsonValueKind.Null ? null : idEl.GetString();
                opsOf.Add(new List<object>
                {
                    LoadoutModel.OpsOf(Op("o2"), id), LoadoutModel.OpsOf(Op("o5"), id), LoadoutModel.OpsOf(Op("o6"), id),
                    LoadoutModel.OpsOf(Op("o1"), id), LoadoutModel.OpsOf(null, id),
                });
            }
            var setOps = new List<object>
            {
                LoadoutModel.SetOps(Op("o1"), "u_a", KitShared.M("potential", 3.0)),
                LoadoutModel.SetOps(Op("o2"), "u_a", KitShared.M("cultivate", 0.0)),
                LoadoutModel.SetOps(Op("o2"), "u_a", KitShared.M("potential", 6.0)),
                LoadoutModel.SetOps(Op("o2"), "u_a", null),
                LoadoutModel.SetOps(Op("o1"), "", KitShared.M("potential", 3.0)),
                LoadoutModel.SetOps(null, "u_a", KitShared.M("potential", 2.0)),
                LoadoutModel.SetOps(Op("o2"), "u_a", KitShared.M("potential", 0.0)),
                LoadoutModel.SetOps(Op("o2"), "u_a", KitShared.M("cultivate", 3.0)),
            };
            var resetOps = new List<object>
            {
                LoadoutModel.ResetOps(Op("o2"), "u_a"), LoadoutModel.ResetOps(Op("o2"), "u_z"),
                LoadoutModel.ResetOps(null, "u_a"), LoadoutModel.ResetOps(Op("o1"), "u_a"),
            };
            var sanitizeOps = new List<object>
            {
                LoadoutModel.SanitizeOps(Op("o2"), IsOp, Changes), LoadoutModel.SanitizeOps(Op("o4"), IsOp, Changes),
                LoadoutModel.SanitizeOps(Op("o6"), IsOp, Changes), LoadoutModel.SanitizeOps(Op("o7"), IsOp, Changes),
                LoadoutModel.SanitizeOps(Op("o8"), IsOp, Changes), LoadoutModel.SanitizeOps(Op("o9"), IsOp, Changes),
                LoadoutModel.SanitizeOps(Op("o2"), IsOp, null), LoadoutModel.SanitizeOps(null, IsOp, Changes),
                LoadoutModel.SanitizeOps(Op("o5"), IsOp, Changes),
            };
            var exportPayload = new List<object>
            {
                LoadoutModel.ExportPayload(Ent("e2"), 0), LoadoutModel.ExportPayload(null, 0),
                LoadoutModel.ExportPayload(Ent("e2"), 1700000000123, Op("o2")),
                LoadoutModel.ExportPayload(Dc("c_a", "x", "c_b", KitShared.M("skill", 0.0)), 0,
                    Dc("u_a", "x", "u_b", KitShared.M("potential", 3.0))),
            };
            var serialize = new List<object>
            {
                LoadoutModel.SerializeExport(Ent("e2"), 0), LoadoutModel.SerializeExport(null, 0, Op("o2")),
            };
            var imports = spec.GetProperty("imports").EnumerateArray()
                .Select(x => (object)LoadoutModel.ParseImport(FromJson(x))).ToList();

            var recordsOf = new List<object>
            {
                KitShared.Get(LoadoutModel.RecordsOf("c_a", C)["base"] as Dictionary<string, object>, "chessId"),
                KitShared.Get(LoadoutModel.RecordsOf("c_a", C)["golden"] as Dictionary<string, object>, "chessId"),
                LoadoutModel.RecordsOf("c_b", C)["golden"],
                LoadoutModel.RecordsOf("nope", C)["base"],
                LoadoutModel.RecordsOf("nope", C)["golden"],
            };
            var skillRecord = new List<object>
            {
                LoadoutModel.SkillRecord(C("c_a"), 0.0), LoadoutModel.SkillRecord(C("c_a"), 1.0),
                LoadoutModel.SkillRecord(C("c_a"), 2.0), LoadoutModel.SkillRecord(C("c_c"), 0.0),
                LoadoutModel.SkillRecord(null, 0.0),
            };
            var moduleRecord = new List<object>
            {
                LoadoutModel.ModuleRecord(C("c_ab"), "m1"), LoadoutModel.ModuleRecord(C("c_ab"), "m2"),
                LoadoutModel.ModuleRecord(C("c_ab"), "none"), LoadoutModel.ModuleRecord(C("c_ab"), null),
                LoadoutModel.ModuleRecord(C("c_db"), "mg"), LoadoutModel.ModuleRecord(C("c_ab"), "zzz"),
                LoadoutModel.ModuleRecord(null, "m1"),
            };
            var chessOptions = new List<object>
            {
                LoadoutModel.ChessOptions(C("c_a"), C("c_ab")), LoadoutModel.ChessOptions(C("c_b"), null),
                LoadoutModel.ChessOptions(C("c_c"), C("c_cb")), LoadoutModel.ChessOptions(C("c_d"), C("c_db")),
                LoadoutModel.ChessOptions(null, null),
            };
            var effectiveChoice = new List<object>();
            foreach (var ch in spec.GetProperty("choices").EnumerateArray())
            {
                var baseId = ch.GetProperty("baseId").GetString();
                effectiveChoice.Add(LoadoutModel.EffectiveChoice(FromJson(ch.GetProperty("entries")), C(baseId), Gd(baseId)));
            }
            var setChoice = new List<object>();
            foreach (var ch in spec.GetProperty("setChoices").EnumerateArray())
            {
                var baseId = ch.GetProperty("baseId").GetString();
                setChoice.Add(LoadoutModel.SetChoice(FromJson(ch.GetProperty("entries")), C(baseId), Gd(baseId),
                    FromJson(ch.GetProperty("patch"))));
            }
            var resetChoice = new List<object>
            {
                LoadoutModel.ResetChoice(Ent("e2"), "c_a"), LoadoutModel.ResetChoice(Ent("e2"), "c_b"),
                LoadoutModel.ResetChoice(null, "c_a"), LoadoutModel.ResetChoice(Ent("e1"), "c_a"),
            };
            var sanitizeEntries = spec.GetProperty("sanitizeEntries").EnumerateArray()
                .Select(x => (object)LoadoutModel.SanitizeEntries(FromJson(x), C)).ToList();
            var selectedSkill = new List<object>
            {
                LoadoutModel.SelectedSkill(null, C("c_a"), C), LoadoutModel.SelectedSkill(Ent("e2"), C("c_a"), C),
                LoadoutModel.SelectedSkill(Ent("e2"), C("c_ab"), C), LoadoutModel.SelectedSkill(null, C("c_b"), C),
                LoadoutModel.SelectedSkill(null, null, C),
            };
            var selectedModule = new List<object>
            {
                LoadoutModel.SelectedModule(null, C("c_ab"), C), LoadoutModel.SelectedModule(Ent("e2"), C("c_ab"), C),
                LoadoutModel.SelectedModule(Ent("e3"), C("c_ab"), C), LoadoutModel.SelectedModule(null, C("c_a"), C),
                LoadoutModel.SelectedModule(null, null, C),
            };
            var isLoadoutSlot = list.Select(x => (object)LoadoutModel.IsLoadoutSlot(x as Dictionary<string, object>)).ToList();
            var rosterIds = roster.Select(x => KitShared.Get(x as Dictionary<string, object>, "chessId")).ToList();
            var filter = new List<object>
            {
                FilterIds(roster, Dc(), Ent("e2"), C, GetBond, Op("o2"), null),
                FilterIds(roster, Dc("tier", 2.0), Ent("e2"), C, GetBond, null, null),
                FilterIds(roster, Dc("prof", "PIONEER"), Ent("e2"), C, GetBond, null, null),
                FilterIds(roster, Dc("bond", "b1"), Ent("e2"), C, GetBond, null, null),
                FilterIds(roster, Dc("query", " 甲 "), Ent("e2"), C, GetBond, null, null),
                FilterIds(roster, Dc("query", "盟约甲"), Ent("e2"), C, GetBond, null, null),
                FilterIds(roster, Dc("changedOnly", true), Ent("e2"), C, GetBond, Op("o2"), null),
                FilterIds(roster, Dc("changedOnly", true), Ent("e1"), C, GetBond, Op("o2"), id => id != "u_a"),
                FilterIds(roster, Dc("tier", 1.0, "query", "甲"), Ent("e2"), C, GetBond, null, null),
            };
            var changedCount = new List<object>
            {
                LoadoutModel.ChangedCount(Ent("e2"), C), LoadoutModel.ChangedCount(Ent("e2"), C, Op("o2"), roster),
                LoadoutModel.ChangedCount(Ent("e1"), C, Op("o2"), roster), LoadoutModel.ChangedCount(null, C),
                LoadoutModel.ChangedCount(Ent("e2"), C, Op("o2"), roster, id => id != "u_a"),
                LoadoutModel.ChangedCount(Ent("e1"), C, Op("o7"), roster),
            };
            var skillLabel = new List<object>
            {
                LoadoutModel.SkillLabel(0.0), LoadoutModel.SkillLabel(1.0), LoadoutModel.SkillLabel(9.0),
                LoadoutModel.SkillLabel(1.5), LoadoutModel.SkillLabel(null),
            };
            var m1 = C("c_ab") != null ? ((List<object>)C("c_ab")["modules"])[0] as Dictionary<string, object> : null;
            var m2 = C("c_ab") != null ? ((List<object>)C("c_ab")["modules"])[1] as Dictionary<string, object> : null;
            var moduleBadge = new List<object>
            {
                LoadoutModel.ModuleBadge(m1), LoadoutModel.ModuleBadge(m2),
                LoadoutModel.ModuleBadge(Dc("type", "SO-B")), LoadoutModel.ModuleBadge(Dc("typeName", "abc")),
                LoadoutModel.ModuleBadge(null, "none"), LoadoutModel.ModuleBadge(null, null), LoadoutModel.ModuleBadge(null, "m1"),
            };
            var traitLines = new List<object>
            {
                LoadoutModel.TraitLines(null), LoadoutModel.TraitLines(Dc()),
                LoadoutModel.TraitLines(Dc("descRaw", "本体", "desc", "备用")), LoadoutModel.TraitLines(Dc("desc", "本体")),
                LoadoutModel.TraitLines(Dc("descRaw", "", "desc", "备用", "moduleDesc", "追加")),
                LoadoutModel.TraitLines(Dc("descRaw", "字", "moduleDescRaw", "R", "moduleDesc", "D")),
                LoadoutModel.TraitLines(Dc("descRaw", "字", "moduleDesc", "")),
            };
            var fullTraitText = new List<object>
            {
                LoadoutModel.FullTraitText(null), LoadoutModel.FullTraitText(Dc()),
                LoadoutModel.FullTraitText(Dc("descRaw", "本体", "moduleDesc", "追加")),
                LoadoutModel.FullTraitText(Dc("desc", "只有本体")),
                LoadoutModel.FullTraitText(Dc("moduleDescRaw", "只有追加")),
            };
            var attrRows = new List<object>
            {
                LoadoutModel.AttrRows(null), LoadoutModel.AttrRows(Dc()),
                LoadoutModel.AttrRows(Dc("atk", 5.0, "res", 0.25, "respawnTime", -5.0, "blockCnt", 0.0,
                    "cost", -3.0, "baseAttackTime", 0.75, "foe", 2.0, "odd", "x")),
                LoadoutModel.AttrRows(Dc("atk", -1.5, "def", 2.5)),
            };
            var skillTags = new List<object>
            {
                LoadoutModel.SkillTags(null), LoadoutModel.SkillTags(Sk0()), LoadoutModel.SkillTags(Sk1()),
                LoadoutModel.SkillTags(Dc("spType", "ON_DEPLOY")), LoadoutModel.SkillTags(Dc("spType", 8.0)),
                LoadoutModel.SkillTags(Dc("spType", "INCREASE_WHEN_TAKEN_DAMAGE", "initSp", 2.0, "spCost", 10.0)),
                LoadoutModel.SkillTags(Dc("durationType", "AMMO", "durationType2", "x")),
                LoadoutModel.SkillTags(Dc("skillType", "PASSIVE", "duration", 3.0)),
                LoadoutModel.SkillTags(Dc("duration", 5.0, "maxChargeTime", 3.0)),
                LoadoutModel.SkillTags(Dc("duration", 0.0, "maxChargeTime", 1.0)),
            };
            var quickSkillTags = new List<object>
            {
                LoadoutModel.QuickSkillTags(null), LoadoutModel.QuickSkillTags(Sk0()), LoadoutModel.QuickSkillTags(Sk1()),
                LoadoutModel.QuickSkillTags(Dc("spType", "ON_DEPLOY")),
                LoadoutModel.QuickSkillTags(Dc("spType", "ON_DEPLOY", "bb", Dc("duration", 4.0))),
                LoadoutModel.QuickSkillTags(Dc("skillType", "PASSIVE", "duration", 0.0)),
                LoadoutModel.QuickSkillTags(Dc("duration", -1.0)),
                LoadoutModel.QuickSkillTags(Dc("durationType", "AMMO")),
                LoadoutModel.QuickSkillTags(Dc("spType", "INCREASE_WHEN_TAKEN_DAMAGE", "duration", 2.0)),
            };
            var loadoutOptions = new List<object>
            {
                LoadoutModel.LoadoutOptions(C("c_a"), C("c_ab")), LoadoutModel.LoadoutOptions(C("c_b"), null),
                LoadoutModel.LoadoutOptions(C("c_c"), C("c_cb")), LoadoutModel.LoadoutOptions(C("c_d"), C("c_db")),
                LoadoutModel.LoadoutOptions(C("c_e"), C("c_eb")),
            };
            var checkLoadout = new List<object>
            {
                LoadoutModel.CheckLoadout(Ent("e2"), C), LoadoutModel.CheckLoadout(Ent("e1"), C),
                LoadoutModel.CheckLoadout(Ent("e3"), C), LoadoutModel.CheckLoadout(Ent("e5"), C),
                LoadoutModel.CheckLoadout(Ent("e6"), C), LoadoutModel.CheckLoadout(Ent("e7"), C),
                LoadoutModel.CheckLoadout(Ent("e9"), C), LoadoutModel.CheckLoadout(Ent("e10"), C),
                LoadoutModel.CheckLoadout(Dc("nope", Dc("skill", 0.0)), C), LoadoutModel.CheckLoadout(null, C),
                LoadoutModel.CheckLoadout(Dc("c_d", Dc("skill", 0.0, "module", "mg")), C),
                LoadoutModel.CheckLoadout(Dc("c_e", Dc("skill", 0.0, "module", "none")), C),
            };
            var checkLoadoutOps = new List<object>
            {
                LoadoutModel.CheckLoadoutOps(null, IsOp, Changes), LoadoutModel.CheckLoadoutOps(Op("o1"), IsOp, Changes),
                LoadoutModel.CheckLoadoutOps(Op("o2"), IsOp, Changes), LoadoutModel.CheckLoadoutOps(Op("o5"), IsOp, Changes),
                LoadoutModel.CheckLoadoutOps(Op("o6"), IsOp, Changes), LoadoutModel.CheckLoadoutOps(Op("o7"), IsOp, Changes),
                LoadoutModel.CheckLoadoutOps(Op("o8"), IsOp, Changes), LoadoutModel.CheckLoadoutOps(Op("o9"), IsOp, Changes),
                LoadoutModel.CheckLoadoutOps(Op("o2"), IsOp, null), LoadoutModel.CheckLoadoutOps(Op("o2"), null, Changes),
                LoadoutModel.CheckLoadoutOps(Dc("u_a", Dc("potential", 3.0, "extra", 1.0)), IsOp, Changes),
                LoadoutModel.CheckLoadoutOps(Dc("u_c", Dc("potential", 2.0)), IsOp, Changes),
            };
            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["pref"] = LoadoutModel.LOADOUT_PREF, ["version"] = LoadoutModel.LOADOUT_VERSION,
                ["kind"] = LoadoutModel.LOADOUT_EXPORT_KIND, ["maxBytes"] = LoadoutModel.LOADOUT_IMPORT_MAX_BYTES,
                ["moduleNone"] = LoadoutModel.MODULE_NONE, ["profOrder"] = LoadoutModel.PROF_ORDER,
                ["profName"] = LoadoutModel.PROF_NAME, ["spType"] = LoadoutModel.SP_TYPE,
                ["attrLabel"] = LoadoutModel.ATTR_LABEL, ["limits"] = LoadoutModel.LOADOUT_LIMITS,
                ["parseStored"] = parseStored, ["parseStoredOps"] = parseStoredOps, ["toStored"] = toStored,
                ["opsOf"] = opsOf, ["setOps"] = setOps, ["resetOps"] = resetOps, ["sanitizeOps"] = sanitizeOps,
                ["exportPayload"] = exportPayload, ["serialize"] = serialize, ["parseImport"] = imports,
                ["recordsOf"] = recordsOf, ["skillRecord"] = skillRecord, ["moduleRecord"] = moduleRecord,
                ["chessOptions"] = chessOptions, ["effectiveChoice"] = effectiveChoice, ["setChoice"] = setChoice,
                ["resetChoice"] = resetChoice, ["sanitizeEntries"] = sanitizeEntries, ["selectedSkill"] = selectedSkill,
                ["selectedModule"] = selectedModule, ["isLoadoutSlot"] = isLoadoutSlot, ["roster"] = rosterIds,
                ["filter"] = filter,
                ["changedCount"] = changedCount, ["skillLabel"] = skillLabel, ["moduleBadge"] = moduleBadge,
                ["traitLines"] = traitLines, ["fullTraitText"] = fullTraitText, ["attrRows"] = attrRows,
                ["skillTags"] = skillTags, ["quickSkillTags"] = quickSkillTags,
                ["loadoutOptions"] = loadoutOptions, ["checkLoadout"] = checkLoadout,
                ["checkLoadoutOps"] = checkLoadoutOps,
            };
            CheckStr("uiloadoutmodel", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ui loadoutmodel pure: " + n + " 项");
        return n;
    }

    static List<object> FilterIds(List<object> roster, Dictionary<string, object> f, object entries,
        Func<string, Dictionary<string, object>> getChess, Func<string, Dictionary<string, object>> getBond,
        object ops, Func<string, bool> potentialCounts)
        => LoadoutModel.FilterRoster(roster, f, entries, getChess, getBond, ops, potentialCounts)
            .Select(x => KitShared.Get(x as Dictionary<string, object>, "chessId")).ToList();

    static Dictionary<string, object> Sk0() => KitShared.M(
        "index", 0.0, "name", "技能一", "skillType", "MANUAL", "spType", "INCREASE_WITH_TIME",
        "durationType", "NONE", "duration", -1.0, "spCost", 20.0, "initSp", 5.0, "maxChargeTime", 1.0);

    static Dictionary<string, object> Sk1() => KitShared.M(
        "index", 1.0, "name", "技能二", "skillType", "MANUAL", "spType", "INCREASE_WHEN_ATTACK",
        "duration", 8.0, "spCost", 30.0, "initSp", 0.0, "maxChargeTime", 2.0);
}

