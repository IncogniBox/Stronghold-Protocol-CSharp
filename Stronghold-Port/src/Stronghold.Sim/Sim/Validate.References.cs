// Stronghold.Sim / Validate.References.cs
//
// 逐行移植自原工程 shared/plugins/validate.js 的参考面：validateReferences（DATA.md 的引用检查）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class Validate
    {
        static readonly Dictionary<string, object> EMPTY = new Dictionary<string, object>(StringComparer.Ordinal);

        static object Get(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> D(object v) => v as Dictionary<string, object> ?? EMPTY;
        static List<object> A(object v) => v as List<object> ?? new List<object>();
        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>模板里的 `${v}`。</summary>
        static string S(object v) => v == null ? "null" : DataUtils.JsString(v);

        /// <summary>递归找非有限数（NaN / Infinity 在 JSON 里会静默变成 null）。</summary>
        static void FindNonFinite(object obj, string path, List<string> outp)
        {
            if (obj is double d)
            {
                if (double.IsNaN(d) || double.IsInfinity(d)) outp.Add(path);
                return;
            }
            if (obj == null || !(obj is Dictionary<string, object> || obj is List<object>)) return;
            if (obj is List<object> list)
            {
                for (int i = 0; i < list.Count; i++) FindNonFinite(list[i], path + "[" + i + "]", outp);
                return;
            }
            foreach (var kv in (Dictionary<string, object>)obj) FindNonFinite(kv.Value, path + "." + kv.Key, outp);
        }

        static string StatusOf(Dictionary<string, object> rec)
            => StandIn.StatusKey(Get(rec, "status") as Dictionary<string, object>);

        /// <summary>DATA.md 的引用检查：集合里的每个引用都指向存在的记录。</summary>
        public static List<object> ValidateReferences(Dictionary<string, object> f, bool officialOwnedSkills = true)
        {
            var errors = new List<object>();
            void Err(string m) => errors.Add(m);

            var config = D(Get(f, "config"));
            var chess = D(Get(f, "chess"));
            var bonds = D(Get(f, "bonds"));
            var garrisons = D(Get(f, "garrisons"));
            var items = D(Get(f, "items"));
            var bands = D(Get(f, "bands"));
            var effects = D(Get(f, "effects"));
            var choices = D(Get(f, "choices"));
            var enemies = D(Get(f, "enemies"));
            var factions = D(Get(f, "factions"));
            var waves = D(Get(f, "waves"));
            var stages = D(Get(f, "stages"));
            var bosses = D(Get(f, "bosses"));
            var tokens = D(Get(f, "tokens"));
            var backups = Get(f, "backups");

            foreach (var kv in f)
            {
                var bad = new List<string>();
                FindNonFinite(kv.Value, kv.Key, bad);
                foreach (var p in bad.Take(5)) Err("non-finite number at " + p);
            }
            foreach (var cv in chess.Values)
            {
                if (!(cv is Dictionary<string, object> c)) continue;
                var cid = S(Get(c, "chessId"));
                var cTokens = A(Get(c, "tokens"));
                if (!chess.ContainsKey(S(Get(c, "baseId")))) Err("chess " + cid + ": baseId missing");
                var goldenId = Get(c, "goldenId");
                if (Truthy(goldenId) && !chess.ContainsKey(S(goldenId))) Err("chess " + cid + ": goldenId missing");
                foreach (var b in A(Get(c, "bonds")))
                    if (!bonds.ContainsKey(S(b))) Err("chess " + cid + ": bond " + S(b) + " missing");
                foreach (var g in A(Get(c, "garrisonIds")))
                    if (!garrisons.ContainsKey(S(g))) Err("chess " + cid + ": garrison " + S(g) + " missing");
                foreach (var t in cTokens)
                    if (!tokens.ContainsKey(S(t))) Err("chess " + cid + ": token " + S(t) + " missing");
                foreach (var t in A(Get(c, "talents")))
                {
                    var tokenKey = Get(t, "tokenKey");
                    if (Truthy(tokenKey) && !cTokens.Any(x => Equals(x, tokenKey)))
                        Err("chess " + cid + ": talent token " + S(tokenKey) + " not in tokens");
                }
                if (Truthy(Get(c, "isDiy"))) continue;
                if (!Truthy(Get(c, "stats"))) Err("chess " + cid + ": no stats");
                if (!Truthy(Get(c, "skill"))) Err("chess " + cid + ": no resolvable skill");
                if (!(Get(c, "rangeGrid") is List<object>)) Err("chess " + cid + ": no range grid");
                // DESIGN §16 的配装选择
                var skills = Get(c, "skills") as List<object>;
                var def = skills?.FirstOrDefault(s => Truthy(Get(s, "isDefault")));
                if (skills == null || skills.Count(s => Truthy(Get(s, "isDefault"))) != 1
                    || !Equals(Get(def, "skillId"), Get(Get(c, "skill"), "skillId")))
                    Err("chess " + cid + ": skills[] without exactly one default = skill");
                var modules = Get(c, "modules");
                if (Truthy(modules))
                {
                    int defCount = A(modules).Count(m => Truthy(Get(m, "isDefault")));
                    bool active = Truthy(Get(Get(c, "module"), "active"));
                    if (defCount != (active ? 1 : 0) || !Truthy(Get(c, "statsBase"))
                        || !Truthy(Get(c, "traitBase")) || !Truthy(Get(c, "talentsBase")))
                        Err("chess " + cid + ": inconsistent module choices");
                }
                if (c.ContainsKey("placement")) Err("chess " + cid + ": placement is not a data field");
                if (c.ContainsKey("placeOnRanged") && !Equals(Get(c, "placeOnRanged"), true))
                    Err("chess " + cid + ": placeOnRanged must be true when present");
                if (Equals(Get(c, "placeOnRanged"), true) && !Equals(Get(c, "position"), "MELEE"))
                    Err("chess " + cid + ": placeOnRanged on a non-MELEE record");
            }
            // 补位 / 自选（data/backups.json）：PRESET 的补位是它自己；NORMAL 都要与补位合成；
            // 每个 DIY 槽都是一对 DIY 棋子，每个原型在两种槽位状态下都有形态；派生羁绊存在。
            if (Truthy(backups))
            {
                foreach (var cv in chess.Values)
                {
                    if (!(cv is Dictionary<string, object> c)) continue;
                    var cid = S(Get(c, "chessId"));
                    var b = Get(c, "backup");
                    var bd = b as Dictionary<string, object>;
                    bool hasChar = bd != null && bd.ContainsKey("charId");
                    var bChar = Get(b, "charId");
                    if (Equals(Get(c, "chessType"), "PRESET") && !Equals(bChar, Get(c, "charId")))
                        Err("chess " + cid + ": a PRESET chess's backup must be itself");
                    if (Equals(Get(c, "chessType"), "DIY") && (!hasChar || bChar != null))
                        Err("chess " + cid + ": a DIY slot has no backup");
                    if (!Equals(Get(c, "chessType"), "NORMAL")) continue;
                    var r = StandIn.StandInRecord(c, backups as Dictionary<string, object>);
                    if (r == null)
                    {
                        Err("chess " + cid + ": no stand-in " + S(bChar) + "@" + StatusOf(c) + " in backups.json");
                        continue;
                    }
                    if (!Truthy(Get(r, "stats")) || !(Get(r, "rangeGrid") is List<object>) || !Truthy(Get(r, "trait")))
                        Err("chess " + cid + ": stand-in " + S(bChar) + " without stats / range / trait");
                    var rSkills = A(Get(r, "skills"));
                    if (!Equals(Get(Get(r, "skill"), "index"), Get(b, "skillIndex"))
                        || rSkills.Count(s => Truthy(Get(s, "isDefault"))) != 1)
                        Err("chess " + cid + ": stand-in skill " + S(Get(b, "skillIndex"))
                            + " is not unlocked at " + StatusOf(c));
                    double equip = NumOf(Get(Get(c, "status"), "equipLevel"));
                    if (Truthy(Get(b, "uniEquipId")) && equip > 0 && !Truthy(Get(Get(r, "module"), "active")))
                        Err("chess " + cid + ": stand-in module " + S(Get(b, "uniEquipId"))
                            + " has no level " + S(equip));
                    var rTokens = A(Get(r, "tokens"));
                    if (rTokens.Count > 0)
                        Err("chess " + cid + ": stand-in " + S(bChar) + " summons "
                            + string.Join(", ", rTokens.Select(S)) + " (no tokens.json variant)");
                }
                var diy = D(Get(backups, "diy"));
                foreach (var kv in D(Get(diy, "slots")))
                {
                    var id = kv.Key;
                    var s = kv.Value as Dictionary<string, object> ?? EMPTY;
                    var slot = Get(chess, id) as Dictionary<string, object>;
                    var golden = Get(chess, S(Get(s, "goldenId"))) as Dictionary<string, object>;
                    if (slot == null || !Truthy(Get(slot, "isDiy")) || Truthy(Get(slot, "isGolden"))
                        || !Equals(Get(slot, "tier"), Get(s, "tier")) || golden == null || !Truthy(Get(golden, "isDiy")))
                    {
                        Err("DIY slot " + id + ": not a DIY chess pair of tier " + S(Get(s, "tier")));
                        continue;
                    }
                    var prototypes = Get(Get(diy, "prototypes"), S(Get(s, "tier"))) as List<object>;
                    if (prototypes == null || prototypes.Count == 0) Err("DIY slot " + id + ": no prototype picks");
                    foreach (var p in prototypes ?? new List<object>())
                    {
                        foreach (var rec in new[] { slot, golden })
                            if (StandIn.UnitForm(backups as Dictionary<string, object>, S(p),
                                    Get(rec, "status") as Dictionary<string, object>) == null)
                                Err("DIY slot " + S(Get(rec, "chessId")) + ": prototype " + S(p)
                                    + " has no form " + StatusOf(rec));
                        var lk = Get(Get(Get(diy, "locked"), S(Get(s, "tier"))), S(p)) as Dictionary<string, object>;
                        if (lk == null)
                        {
                            Err("DIY slot " + id + ": prototype " + S(p) + " has no locked selection");
                            continue;
                        }
                        foreach (var rec in new[] { slot, golden })
                        {
                            var form = StandIn.UnitForm(backups as Dictionary<string, object>, S(p),
                                Get(rec, "status") as Dictionary<string, object>);
                            double recEquip = NumOf(Get(Get(rec, "status"), "equipLevel"));
                            if (form != null && !A(Get(form, "skills")).Any(x => Equals(Get(x, "index"), Get(lk, "skillIndex"))))
                                Err("DIY slot " + S(Get(rec, "chessId")) + ": prototype " + S(p)
                                    + " has no skill " + S(Get(lk, "skillIndex")) + " at " + StatusOf(rec));
                            if (form != null && Truthy(Get(lk, "uniEquipId")) && recEquip > 0
                                && !A(Get(form, "modules")).Any(m => Equals(Get(m, "uniEquipId"), Get(lk, "uniEquipId"))))
                                Err("DIY slot " + S(Get(rec, "chessId")) + ": prototype " + S(p)
                                    + " has no module " + S(Get(lk, "uniEquipId")) + " at " + StatusOf(rec));
                        }
                    }
                    // 每个已拥有的选项：两种槽位状态下的形态、每个技能，精英时还有该角色的每个模组
                    foreach (var p in A(Get(diy, "ownedPool")))
                    {
                        var u = D(Get(Get(backups, "units"), S(p)));
                        foreach (var rec in new[] { slot, golden })
                        {
                            var form = StandIn.UnitForm(backups as Dictionary<string, object>, S(p),
                                Get(rec, "status") as Dictionary<string, object>);
                            if (form == null)
                            {
                                Err("DIY slot " + S(Get(rec, "chessId")) + ": owned pick " + S(p)
                                    + " has no form " + StatusOf(rec));
                                continue;
                            }
                            var formSkills = A(Get(form, "skills"));
                            if (officialOwnedSkills && formSkills.Count != 3)
                                Err("DIY slot " + S(Get(rec, "chessId")) + ": owned pick " + S(p) + " has "
                                    + S((double)formSkills.Count) + " skills at " + StatusOf(rec));
                            var ids = D(Get(u, "moduleNames"))
                                .Where(x => !Equals(Get(x.Value, "typeName"), "ORIGINAL"))
                                .Select(x => x.Key).ToList();
                            double recEquip = NumOf(Get(Get(rec, "status"), "equipLevel"));
                            var formModules = A(Get(form, "modules")).Select(m => Get(m, "uniEquipId")).ToList();
                            if (recEquip > 0
                                && Notices.Stringify(formModules) != Notices.Stringify(ids.Cast<object>().ToList()))
                                Err("DIY slot " + S(Get(rec, "chessId")) + ": owned pick " + S(p) + " modules "
                                    + string.Join(",", formModules.Select(S)) + " ≠ " + string.Join(",", ids));
                            foreach (var t in A(Get(form, "tokens")))
                                if (!Truthy(Get(Get(Get(Get(backups, "tokens"), S(t)), "variants"),
                                        S(p) + "@" + StatusOf(rec))))
                                    Err("DIY pick " + S(p) + "@" + StatusOf(rec)
                                        + ": summon " + S(t) + " has no variant in backups.json tokens");
                        }
                    }
                }
                foreach (var kv in D(Get(diy, "operators")))
                    foreach (var b2 in A(Get(kv.Value, "bonds")))
                        if (!bonds.ContainsKey(S(b2))) Err("DIY pick " + kv.Key + ": bond " + S(b2) + " missing");
                foreach (var id in D(Get(backups, "tokens")).Keys)
                    if (tokens.ContainsKey(id)) Err("backups.json token " + id + " is also a tokens.json record");
            }
            foreach (var bv in bonds.Values)
            {
                var b = bv as Dictionary<string, object> ?? EMPTY;
                var bid = S(Get(b, "bondId"));
                foreach (var m in A(Get(b, "members")))
                    if (!chess.ContainsKey(S(m))) Err("bond " + bid + ": member " + S(m) + " missing");
                if (A(Get(b, "thresholds")).Count == 0) Err("bond " + bid + ": no thresholds");
                if (!effects.ContainsKey(S(Get(b, "effectId")))) Err("bond " + bid + ": effect " + S(Get(b, "effectId")) + " missing");
            }
            foreach (var iv in items.Values)
            {
                var it = iv as Dictionary<string, object> ?? EMPTY;
                var iid = S(Get(it, "id"));
                if (!effects.ContainsKey(S(Get(it, "effectId")))) Err("item " + iid + ": effect missing");
                var g = Get(it, "goldenId");
                if (Truthy(g) && !items.ContainsKey(S(g))) Err("item " + iid + ": golden missing");
                var gb = Get(it, "giveBondId");
                if (Truthy(gb) && !bonds.ContainsKey(S(gb))) Err("item " + iid + ": giveBond " + S(gb) + " missing");
                var rb = Get(it, "requiresBondId");
                if (Truthy(rb) && !bonds.ContainsKey(S(rb))) Err("item " + iid + ": requiresBond " + S(rb) + " missing");
            }
            foreach (var bv in bands.Values)
                if (!effects.ContainsKey(S(Get(bv, "effectId"))))
                    Err("band " + S(Get(bv, "bandId")) + ": effect missing");
            foreach (var bv in bands.Values)
                foreach (var id in A(Get(bv, "bondIds")))
                    if (!bonds.ContainsKey(S(id))) Err("band " + S(Get(bv, "bandId")) + ": bond " + S(id) + " missing");
            foreach (var wv in waves.Values)
            {
                var w = wv as Dictionary<string, object> ?? EMPTY;
                var wid = S(Get(w, "id"));
                foreach (var sp in A(Get(w, "spawns")))
                {
                    if (Truthy(Get(sp, "action"))) continue;
                    if (!enemies.ContainsKey(S(Get(sp, "key"))))
                        Err("wave " + wid + ": enemy " + S(Get(sp, "key")) + " missing");
                    if (!Truthy(At(Get(w, "routes") as List<object>, Get(sp, "routeIndex"))))
                        Err("wave " + wid + ": route " + S(Get(sp, "routeIndex")) + " missing");
                }
                foreach (var bn in D(Get(w, "branches")))
                    foreach (var phase in A(bn.Value))
                        foreach (var sp in A(phase))
                        {
                            if (Truthy(Get(sp, "action"))) continue;
                            if (!enemies.ContainsKey(S(Get(sp, "key"))))
                                Err("wave " + wid + " branch " + bn.Key + ": enemy " + S(Get(sp, "key")) + " missing");
                            if (!Truthy(At(Get(w, "extraRoutes") as List<object>, Get(sp, "routeIndex"))))
                                Err("wave " + wid + " branch " + bn.Key + ": extraRoute " + S(Get(sp, "routeIndex")) + " missing");
                        }
                foreach (var k in D(Get(w, "overrides")).Keys)
                    if (!enemies.ContainsKey(k)) Err("wave " + wid + ": override for unknown enemy " + k);
            }
            foreach (var sv in stages.Values)
            {
                var s = sv as Dictionary<string, object> ?? EMPTY;
                var rows = A(Get(s, "rows"));
                if (rows.Count != 19 || rows.Any(r => (r as string)?.Length != 21))
                    Err("stage " + S(Get(s, "id")) + ": not 19x21");
                if (rows.Any(r => r is string rs && rs.Contains("?")))
                    Err("stage " + S(Get(s, "id")) + ": unknown tile glyph");
            }
            // 1 / 2 个助战的被逃逸关卡（config.unite.templates）有对应的地图记录（kind 'unite'）
            foreach (var kv in D(Get(D(Get(config, "unite")), "templates")))
            {
                var id = S(kv.Value);
                var st = Get(stages, id) as Dictionary<string, object>;
                if (!Equals(Get(st, "kind"), "unite") || !Equals(Get(st, "helpers"), NumOf(kv.Key))
                    || Truthy(Get(st, "active")))
                    Err("unite template " + id + ": no inactive 联防 stage for " + kv.Key + " helper(s)");
            }
            foreach (var mv in D(Get(config, "modes")).Values)
            {
                var m = mv as Dictionary<string, object> ?? EMPTY;
                var mid = S(Get(m, "modeId"));
                foreach (var rkv in D(Get(m, "rounds")))
                {
                    var rd = D(rkv.Value);
                    var tpls = Truthy(Get(rd, "template"))
                        ? new List<object> { Get(rd, "template") }
                        : D(Get(rd, "bossTemplates")).Values.ToList();
                    if (tpls.Count == 0) Err("mode " + mid + " round " + rkv.Key + ": no template");
                    foreach (var t in tpls)
                        if (!waves.ContainsKey(S(t)))
                            Err("mode " + mid + " round " + rkv.Key + ": template " + S(t) + " missing");
                }
                foreach (var s in A(Get(m, "stages")))
                    if (!stages.ContainsKey(S(s))) Err("mode " + mid + ": stage " + S(s) + " missing");
                foreach (var b in A(Get(m, "activeBondIds")).Concat(A(Get(m, "inactiveBondIds"))))
                    if (!bonds.ContainsKey(S(b))) Err("mode " + mid + ": bond " + S(b) + " missing");
            }
            foreach (var bv in bosses.Values)
                if (!enemies.ContainsKey(S(Get(bv, "enemyKey"))))
                    Err("boss " + S(Get(bv, "bossId")) + ": enemy missing");
            foreach (var ev in D(Get(factions, "entries")).Values)
            {
                var e = ev as Dictionary<string, object> ?? EMPTY;
                var keys = new List<object> { Get(e, "key") };
                keys.AddRange(A(Get(e, "N")).Select(x => Get(x, "key")));
                keys.AddRange(A(Get(e, "E")).Select(x => Get(x, "key")));
                foreach (var k in keys)
                    if (!enemies.ContainsKey(S(k))) Err("faction " + S(Get(e, "key")) + ": enemy " + S(k) + " missing");
            }
            foreach (var card in A(Get(Get(choices, "cards"), "bounty")))
                foreach (var a in A(Get(card, "adds")))
                {
                    var ek = Get(a, "enemyKey");
                    if (Truthy(ek) && !enemies.ContainsKey(S(ek)))
                        Err("bounty " + S(Get(card, "effectId")) + ": enemy " + S(ek) + " missing");
                }
            foreach (var kv in D(Get(choices, "pools")))
            {
                var p = kv.Value as Dictionary<string, object> ?? EMPTY;
                var ids = A(Get(p, "items")).Concat(A(Get(p, "weighted")).Select(x => x is List<object> wl ? wl.FirstOrDefault() : null));
                foreach (var id in ids)
                    if (!Truthy(id) || !(items.ContainsKey(S(id)) || chess.ContainsKey(S(id))))
                        Err("pool " + kv.Key + ": unresolved entry " + S(id));
            }
            foreach (var tv in tokens.Values)
            {
                var t = tv as Dictionary<string, object> ?? EMPTY;
                var tid = S(Get(t, "tokenId"));
                if (!Truthy(Get(t, "stats"))) Err("token " + tid + ": no stats");
                foreach (var kv in D(Get(t, "variants")))
                {
                    var v = kv.Value as Dictionary<string, object> ?? EMPTY;
                    var srcs = Get(v, "sources");
                    if (!(srcs is List<object> sl) || sl.Count == 0)
                        Err("token " + tid + "@" + kv.Key + ": no sources");
                }
            }
            foreach (var ev in enemies.Values)
            {
                var e = ev as Dictionary<string, object> ?? EMPTY;
                var s = D(Get(e, "stats"));
                var key = S(Get(e, "key"));
                double rr = NumOf(Get(s, "rangeRadius"));
                if (!(rr >= 0) || (Equals(Get(e, "applyWay"), "MELEE") && rr != 0))
                    Err("enemy " + key + ": rangeRadius " + S(Get(s, "rangeRadius"))
                        + " (" + S(Get(e, "applyWay")) + ")");
                if (!(NumOf(Get(s, "maxHp")) > 0) || !(NumOf(Get(s, "bat")) > 0)
                    || !(NumOf(Get(s, "aspd")) >= 0) || !(NumOf(Get(s, "moveSpeed")) >= 0)
                    || !(NumOf(Get(s, "lpr")) >= 0))
                    Err("enemy " + key + ": bad core stats "
                        + Notices.Stringify(KitShared.M("maxHp", Get(s, "maxHp"), "bat", Get(s, "bat"),
                            "aspd", Get(s, "aspd"), "moveSpeed", Get(s, "moveSpeed"), "lpr", Get(s, "lpr"))));
            }
            return errors;
        }

        /// <summary>JS 的 Number()（这里只用于数据里已有的数字 / 字符串）。</summary>
        static double NumOf(object v)
        {
            if (v is double d) return d;
            if (v is string s && double.TryParse(s.Trim(), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var r)) return r;
            return double.NaN;
        }

        static int IntOf(object v)
            => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) ? (int)d : -1;

        /// <summary>JS 的 `list[i]`：越界 / 非整数下标都给 undefined（这里用 null）。</summary>
        static object At(List<object> list, object idx)
        {
            int i = IntOf(idx);
            return list != null && i >= 0 && i < list.Count ? list[i] : null;
        }
    }
}
