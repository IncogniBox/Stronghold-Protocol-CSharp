// Stronghold.Sim / WorkshopOperators.cs
//
// 逐行移植自原工程 shared/workshop.js 的 `workshopOperatorEntries`：把包声明的自选池干员解析成池条目 ——
// 名字 / 星级 / 职业来自本包的 `units.json` 记录，盟约与 powers 来自 `pack.json.operators`；每条拒绝都点名。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class WorkshopOperators
    {
        static object Get(object o, string k) => o is Dictionary<string, object> d ? Json.Get(d, k) : null;
        static bool IsPlainObj(object v) => v is Dictionary<string, object>;
        static string JsStr(object v) => v == null ? "null" : DataUtils.JsString(v);

        static string JsonStringifyField(Dictionary<string, object> d, string key)
        {
            if (!d.ContainsKey(key)) return "undefined";
            var v = d[key];
            return RecordDiff.Stringify(v);
        }

        /// <summary>返回 `{ entries: [{ pack, id, rec }], errors: [...] }`（池的落地由 applyWorkshop 负责）。</summary>
        public static Dictionary<string, object> WorkshopOperatorEntries(object data, object packs)
        {
            var entries = new List<object>();
            var errors = new List<object>();
            var list = (packs as List<object> ?? new List<object>())
                .Where(p => p is Dictionary<string, object> && Get(p, "id") is string sid && sid.Length > 0)
                .OrderBy(p => (string)Get(p, "id"), StringComparer.Ordinal)
                .ToList();
            var dataDict = data as Dictionary<string, object>;
            var units = Get(Get(dataDict, "backups"), "units") as Dictionary<string, object>
                ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var bonds = Get(dataDict, "bonds") as Dictionary<string, object>
                ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var claimed = new Dictionary<string, string>(StringComparer.Ordinal);
            var diyData = new DiyData
            {
                chess = Get(dataDict, "chess") as Dictionary<string, object>,
                backups = Get(dataDict, "backups") as Dictionary<string, object>,
            };

            foreach (var packObj in list)
            {
                var pack = (Dictionary<string, object>)packObj;
                var packId = (string)Get(pack, "id");
                var declared = Get(pack, "operators") as Dictionary<string, object>
                    ?? new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var charId in declared.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList())
                {
                    var decl = Get(declared, charId) as Dictionary<string, object>
                        ?? new Dictionary<string, object>(StringComparer.Ordinal);
                    var unit = Get(units, charId) as Dictionary<string, object>;
                    if (unit == null)
                    {
                        errors.Add(KitShared.M("pack", packId, "file", "backups", "id", charId, "code", "OPERATOR_NO_UNIT",
                            "reason", "\"" + charId + "\" has no units record in this pack — declare it in units.json (the 自选池 entry derives its name / rarity / profession from that record)"));
                        continue;
                    }
                    var rarity = Get(unit, "rarity");
                    if (!(rarity is double rd) || rd != 6)
                    {
                        errors.Add(KitShared.M("pack", packId, "file", "backups", "id", charId, "code", "OPERATOR_NOT_SIX",
                            "reason", "\"" + charId + "\" is rarity " + JsonStringifyField(unit, "rarity")
                                + ", not 6 — the 自选池 is the 6★ path; a 5★ or lower operator goes through the workshop chess registry instead (content.chess + kits/<chessId>.js)"));
                        continue;
                    }
                    var declBonds = Get(decl, "bonds") as List<object> ?? new List<object>();
                    var unknown = declBonds.Where(x => !IsPlainObj(Get(bonds, JsStr(x)))).ToList();
                    if (unknown.Count > 0)
                    {
                        errors.Add(KitShared.M("pack", packId, "file", "backups", "id", charId, "code", "OPERATOR_BOND_UNKNOWN",
                            "reason", "\"" + charId + "\" declares the bond(s) "
                                + string.Join(", ", unknown.Select(x => "\"" + JsStr(x) + "\""))
                                + ", which data/bonds.json does not have — that bond would simply never appear in a match (a mistyped id fails silently; check data/bonds.json for the exact id, e.g. \"egirShip\")"));
                        continue;
                    }
                    var forms = Get(unit, "forms") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
                    var missing = Diy.RequiredUnitForms(diyData).Where(f => !IsPlainObj(Get(forms, f))).ToList();
                    if (missing.Count > 0)
                    {
                        errors.Add(KitShared.M("pack", packId, "file", "backups", "id", charId, "code", "OPERATOR_FORM_MISSING",
                            "reason", "\"" + charId + "\" has no unit form for "
                                + string.Join(", ", missing.Select(f => "\"" + f + "\""))
                                + " — the 自选 slots' normal and elite records both need one (data/backups.json diy.slots => chess status), and a pool member without them cannot be picked: `node tools/golden.mjs` throws and the golden / ci suites go down with it. Copy the missing form(s) from the operator record you derived this one from"));
                        continue;
                    }
                    if (claimed.TryGetValue(charId, out var holder))
                    {
                        errors.Add(KitShared.M("pack", packId, "file", "backups", "id", charId, "code", "PACK_ID_COLLISION",
                            "definedBy", holder,
                            "reason", "\"" + charId + "\" is already contributed by pack \"" + holder
                                + "\" — the pack with the smaller id keeps it (DESIGN §28.3). Rename this record, or let \""
                                + holder + "\" drop it; an \"overrides\" entry does not win against another pack"));
                        continue;
                    }
                    claimed[charId] = packId;
                    var rec = new Dictionary<string, object>(StringComparer.Ordinal);
                    rec["name"] = Get(unit, "name");
                    rec["rarity"] = Get(unit, "rarity");
                    rec["profession"] = Get(unit, "profession");
                    rec["subProfessionId"] = Get(unit, "subProfessionId");
                    rec["obtainable"] = true;
                    rec["powers"] = new List<object>(Get(decl, "powers") as List<object> ?? new List<object>());
                    rec["bonds"] = new List<object>(declBonds);
                    entries.Add(KitShared.M("pack", packId, "id", charId, "rec", rec));
                }
            }
            return KitShared.M("entries", entries, "errors", errors);
        }
    }
}
