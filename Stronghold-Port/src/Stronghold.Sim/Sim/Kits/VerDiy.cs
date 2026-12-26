// Stronghold.Sim / Kits/VerDiy.cs
//
// 逐行移植自原工程 server/sim/content/kits/ops/ver-diy.js 与 shared/borrow.js：另一份官方版本的自选棋子
// （charId 键）借用 tier kit 的构建器。每个技能用「选中该技能」的视角重建，body（talents/install/trait）只跑一次。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class Kits
    {
        sealed class BorrowPart
        {
            public string key, skillId;
            public double? tier;
        }

        sealed class BorrowView
        {
            public Dictionary<string, object> bb, chess, def;
        }

        static BorrowPart Bp(string key, string skillId, double? tier = null)
            => new BorrowPart { key = key, skillId = skillId, tier = tier };

        static Content.KitBuilder PartBuilder(BorrowPart p)
            => Registry.TryGetValue(p.key, out var b) ? b as Content.KitBuilder : null;

        static Dictionary<string, object> AsGenericSkill(Dictionary<string, object> rec)
        {
            var o = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = KitShared.Get(rec, "skillId"),
                ["description"] = VersionKitShared.DescOf(rec),
                ["maxCharges"] = KitShared.Get(rec, "maxChargeTime") ?? KitShared.Get(rec, "maxCharges") ?? 1.0,
                ["skillType"] = KitShared.Get(rec, "skillType"),
                ["durationType"] = KitShared.Get(rec, "durationType"),
                ["duration"] = KitShared.Get(rec, "duration"),
                ["spCost"] = KitShared.Get(rec, "spCost"),
                ["initSp"] = KitShared.Get(rec, "initSp"),
                ["bb"] = KitShared.Get(rec, "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal),
                ["rangeGrid"] = KitShared.Get(rec, "rangeGrid"),
            };
            return o;
        }

        static BorrowView BorrowViewFor(Dictionary<string, object> chess, Dictionary<string, object> def,
            Dictionary<string, object> rec)
        {
            var ds = KitShared.Obj(def, "skill") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var skill = new Dictionary<string, object>(ds, StringComparer.Ordinal)
            {
                ["id"] = KitShared.Get(rec, "skillId"),
                ["bb"] = KitShared.Get(rec, "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal),
                ["duration"] = KitShared.Get(rec, "duration"),
                ["durationType"] = KitShared.Get(rec, "durationType"),
                ["spCost"] = KitShared.Get(rec, "spCost"),
                ["initSp"] = KitShared.Get(rec, "initSp"),
                ["maxCharges"] = KitShared.Get(rec, "maxChargeTime") ?? KitShared.Get(ds, "maxCharges") ?? 1.0,
                ["description"] = VersionKitShared.DescOf(rec),
                ["rangeGrid"] = KitShared.Get(rec, "rangeGrid"),
                ["skillType"] = KitShared.Get(rec, "skillType"),
                ["trigger"] = KitShared.Get(rec, "trigger"),
            };
            var raw = KitShared.Obj(def, "raw") ?? chess ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var raw2 = new Dictionary<string, object>(raw, StringComparer.Ordinal) { ["skill"] = rec };
            var vchess = new Dictionary<string, object>(chess ?? new Dictionary<string, object>(StringComparer.Ordinal),
                StringComparer.Ordinal) { ["skill"] = rec };
            var vdef = new Dictionary<string, object>(def ?? new Dictionary<string, object>(StringComparer.Ordinal),
                StringComparer.Ordinal) { ["skill"] = skill, ["raw"] = raw2 };
            return new BorrowView
            {
                bb = KitShared.Get(rec, "bb") as Dictionary<string, object>
                     ?? new Dictionary<string, object>(StringComparer.Ordinal),
                chess = vchess,
                def = vdef,
            };
        }

        static object SpecFrom(BorrowPart part, string id, Dictionary<string, object> rec,
            Dictionary<string, object> chess, Dictionary<string, object> def)
        {
            var builder = PartBuilder(part);
            if (builder == null) return null;
            var v = BorrowViewFor(chess, def, rec);
            var built = builder(v.bb, v.chess, v.def);
            if (built == null) return null;
            var map = KitShared.Get(built, "skills") as Dictionary<string, object>;
            if (map != null && map.TryGetValue(id, out var sp) && sp != null) return sp;
            if (id == part.skillId) return KitShared.Get(built, "skill");
            return null;
        }

        static Dictionary<string, object> BorrowTierKits(List<BorrowPart> parts,
            Dictionary<string, object> bb, Dictionary<string, object> chess, Dictionary<string, object> def)
        {
            string selected = (KitShared.Get(KitShared.Obj(chess, "skill"), "skillId") as string)
                              ?? (KitShared.Get(KitShared.Obj(def, "skill"), "id") as string);
            var owner = parts.FirstOrDefault(p => p.skillId == selected)
                        ?? parts.FirstOrDefault(p => p.tier != null && p.tier == KitShared.Num(KitShared.Get(def, "tier")))
                        ?? parts[0];
            var ob = PartBuilder(owner);
            var body = ob != null ? ob(bb ?? new Dictionary<string, object>(StringComparer.Ordinal), chess, def)
                : null;
            if (body == null) body = new Dictionary<string, object>(StringComparer.Ordinal);

            var ids = new List<string>();
            var list = KitShared.ListOf(chess, "skills");
            if (list != null)
                foreach (var x in list)
                {
                    if (!(x is Dictionary<string, object> sd)) continue;
                    var id = KitShared.Get(sd, "skillId") as string;
                    if (!string.IsNullOrEmpty(id) && !ids.Contains(id)) ids.Add(id);
                }
            if (!string.IsNullOrEmpty(selected) && !ids.Contains(selected)) ids.Add(selected);

            var skills = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var id in ids)
            {
                var rec = KitShared.SkillRec(chess, id);
                object spec = null;
                if (rec != null)
                {
                    var ordered = parts.Where(p => p.skillId == id)
                        .Concat(parts.Where(p => p.skillId != id)).ToList();
                    foreach (var part in ordered)
                    {
                        try { spec = SpecFrom(part, id, rec, chess, def); }
                        catch { spec = null; }
                        if (spec != null) break;
                    }
                    if (spec == null)
                        spec = Generic.SkillSpecOf(AsGenericSkill(rec),
                            KitShared.Obj(rec, "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal), def);
                }
                if (spec != null) skills[id] = spec;
            }

            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in body)
                if (kv.Key != "skill" && kv.Key != "skills") outp[kv.Key] = kv.Value;
            outp["skills"] = skills;
            object sel = null;
            if (!string.IsNullOrEmpty(selected)) skills.TryGetValue(selected, out sel);
            outp["skill"] = sel;
            return outp;
        }

        /// <summary>ver-diy.js 的 34 个自选 charId → 借用的 tier kit 部分。</summary>
        static void AddVerDiyKits(Action<string, Content.KitBuilder> add)
        {
            void AddBorrow(string charId, params BorrowPart[] parts)
                => add(charId, (bb, chess, def) => BorrowTierKits(parts.ToList(), bb, chess, def));

            AddBorrow("char_136_hsguma", Bp("chess_char_4_17_a", "skchr_hsguma_2", 4));
            AddBorrow("char_172_svrash", Bp("chess_char_4_22_a", "skchr_svrash_3", 4));
            AddBorrow("char_213_mostma", Bp("chess_char_4_02_a", "skchr_mostma_3", 4));
            AddBorrow("char_245_cello", Bp("chess_char_6_09_a", "skchr_cello_1", 6));
            AddBorrow("char_291_aglina", Bp("chess_char_5_20_a", "skchr_aglina_3", 5));
            AddBorrow("char_332_archet", Bp("chess_char_3_21_a", "skchr_archet_3", 3));
            AddBorrow("char_391_rosmon", Bp("chess_char_6_12_a", "skchr_rosmon_2", 6));
            AddBorrow("char_420_flamtl", Bp("chess_char_4_19_a", "skchr_flamtl_3", 4));
            AddBorrow("char_423_blemsh", Bp("chess_char_3_12_a", "skchr_blemsh_3", 3));
            AddBorrow("char_426_billro", Bp("chess_char_4_24_a", "skchr_billro_2", 4));
            AddBorrow("char_427_vigil", Bp("chess_char_3_19_a", "skchr_vigil_3", 3));
            AddBorrow("char_430_fartth", Bp("chess_char_4_20_a", "skchr_fartth_3", 4));
            AddBorrow("char_1014_nearl2", Bp("chess_char_6_17_a", "skchr_nearl2_3", 6));
            AddBorrow("char_1020_reed2", Bp("chess_char_6_08_a", "skchr_reed2_3", 6));
            AddBorrow("char_1026_gvial2",
                Bp("chess_char_4_23_a", "skchr_gvial2_3", 4),
                Bp("chess_char_5_18_a", "skchr_gvial2_2", 5));
            AddBorrow("char_1038_whitw2", Bp("chess_char_6_18_a", "skchr_whitw2_3", 6));
            AddBorrow("char_1045_svash2", Bp("chess_char_5_14_a", "skchr_svash2_2", 5));
            AddBorrow("char_1046_sbell2", Bp("chess_char_6_02_a", "skchr_sbell2_3", 6));
            AddBorrow("char_1047_halo2", Bp("chess_char_6_16_a", "skchr_halo2_3", 6));
            AddBorrow("char_2015_dusk", Bp("chess_char_5_12_a", "skchr_dusk_1", 5));
            AddBorrow("char_4010_etlchi", Bp("chess_char_5_06_a", "skchr_etlchi_3", 5));
            AddBorrow("char_4039_horn", Bp("chess_char_5_08_a", "skchr_horn_3", 5));
            AddBorrow("char_4064_mlynar", Bp("chess_char_5_19_a", "skchr_mlynar_3", 5));
            AddBorrow("char_4082_qiubai", Bp("chess_char_6_15_a", "skchr_qiubai_3", 6));
            AddBorrow("char_4146_nymph", Bp("chess_char_5_22_a", "skchr_nymph_2", 5));
            AddBorrow("char_103_angel", Bp("chess_char_3_01_a", "skchr_angel_3", 3));
            AddBorrow("char_222_bpipe", Bp("chess_char_4_07_a", "skchr_bpipe_2", 4));
            AddBorrow("char_311_mudrok", Bp("chess_char_4_18_a", "skchr_mudrok_2", 4));
            AddBorrow("char_1028_texas2", Bp("chess_char_4_16_a", "skchr_texas2_3", 4));
            AddBorrow("char_1032_excu2", Bp("chess_char_5_01_a", "skchr_excu2_2", 5));
            AddBorrow("char_1033_swire2", Bp("chess_char_3_04_a", "skchr_swire2_2", 3));
            AddBorrow("char_1041_angel2", Bp("chess_char_6_13_a", "skchr_angel2_2", 6));
            AddBorrow("char_4056_titi", Bp("chess_char_5_02_a", "skchr_titi_3", 5));
            AddBorrow("char_4087_ines", Bp("chess_char_4_04_a", "skchr_ines_2", 4));
            AddBorrow("char_4194_rmixer", Bp("chess_char_4_01_a", "skchr_rmixer_3", 4));
        }
    }
}
