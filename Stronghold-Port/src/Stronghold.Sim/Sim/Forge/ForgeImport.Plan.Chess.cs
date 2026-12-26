// Stronghold.Sim / Forge/ForgeImport.Plan.Chess.cs
//
// `planForgeImport` 第二段之二（原工程 forgeImport.js 2073–2374 行）：
//   * `chessUnit` / `mapChessPair` / `mapChessRecords` —— chess.json 的 _a/_b 成对映射（商店棋子或自选）；
//   * 内容表循环：官方已存在的记录只认 overrides 的逐叶子补丁；新记录只自动导入敌人 / 干员 / 成对棋子；
//   * 盟约成员（members / visibleMembers）的增删合成；
//   * 技能 id → 记录 id 的改名（rewriteForgeIds）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class ForgeImport
    {
        sealed partial class Planner
        {
            List<string> declaredContent = new List<string>();

            // ---- chessUnit / mapChessPair（2073–2257）---------------------------------------------------

            Dictionary<string, object> ChessUnit(Dictionary<string, object> rec)
            {
                if (Get(rec, "charId") is string charId && charId.Length > 0)
                {
                    if (packUnitIds.TryGetValue(charId, out var key)) return KitShared.M("kind", "pack", "charId", charId, "key", key);
                    return OfficialChar(charId) ? KitShared.M("kind", "official", "charId", charId) : null;
                }
                if (IsObj(Get(rec, "assets")) && ((Dictionary<string, object>)Get(rec, "assets")).Values.Any(v => v is string s && s.Length > 0))
                    return KitShared.M("kind", "assets");
                return null;
            }

            void MapChessPair(string basePairId, Dictionary<string, object> normal, Dictionary<string, object> elite)
            {
                if (Get(normal, "charId") is string char0 && System.Text.RegularExpressions.Regex.IsMatch(char0, "^char_[0-9]+_") && !InstalledChar(char0))
                {
                    try
                    {
                        var u = DeriveChar(char0, Get(normal, "tier"));
                        var fs = ((Dictionary<string, object>)Get(u, "forms")).Values.ToList();
                        Dictionary<string, object> Fill(Dictionary<string, object> r, object f)
                        {
                            var outp = new Dictionary<string, object>(u, StringComparer.Ordinal);
                            outp.Remove("forms"); outp.Remove("moduleNames");
                            if (f is Dictionary<string, object> fd) foreach (var kv in fd) outp[kv.Key] = kv.Value;
                            foreach (var kv in r) outp[kv.Key] = kv.Value;
                            return outp;
                        }
                        normal = Fill(normal, fs[0]);
                        elite = Fill(elite, fs[fs.Count - 1]);
                    }
                    catch (Exception e)
                    {
                        Skip("chess:" + basePairId + "#official", e.Message, e.Message, null, "operators");
                        return;
                    }
                }
                string label = "chess:" + basePairId;
                string name = Get(normal, "name") is string n ? SliceChars(n.Trim(), 60) : "";
                string profession = ProfessionOf(Get(normal, "profession"));
                string sub = Get(normal, "subProfessionId") is string s ? SliceChars(s.Trim(), 40) : "";
                if (name.Length == 0 || !PROFESSIONS.Contains(profession) || sub.Length == 0)
                {
                    Skip(label, "棋子缺名字、职业或分支，没有导入。", "The chess record lacks a name, profession or branch, so it was not imported.", null, "operators");
                    return;
                }
                double tier = IsInteger(Get(normal, "tier")) && (double)Get(normal, "tier") >= 1 && (double)Get(normal, "tier") <= 7 ? (double)Get(normal, "tier") : 0;
                if (tier == 0)
                {
                    Skip(label, "阶级（tier）不在 1–7，没有导入。", "The tier is not from 1 to 7, so it was not imported.", null, "operators");
                    return;
                }
                double rarity = IsInteger(Get(normal, "rarity")) && (double)Get(normal, "rarity") >= 1 && (double)Get(normal, "rarity") <= 6 ? (double)Get(normal, "rarity") : 0;
                if (rarity == 0)
                {
                    rarity = Math.Min(tier, 6);
                    Assume("chess-rarity", "棋子没有 1–6 的星级时，星级写成它的阶级。", "A chess record without a rarity from 1 to 6 takes its tier as the rarity.");
                }
                var unit = ChessUnit(normal);
                if (unit == null)
                {
                    Skip(label,
                        "棋子的 charId（" + SliceChars(JsStr(Get(normal, "charId") ?? "null"), 40) + "）既不是官方干员，也不是本包 units.json 里的干员，assets 里也没有官方干员的美术，没有导入。",
                        "The chess record's charId (" + SliceChars(JsStr(Get(normal, "charId") ?? "null"), 40) + ") is neither an official operator nor a unit of this pack's units.json, and its assets name no official art, so it was not imported.",
                        null, "operators");
                    return;
                }
                string position = PositionOf(Get(normal, "position"), profession);
                string @as = "chess";
                if (Equals(Get(normal, "isDiy"), true) && rarity == 6)
                {
                    @as = "diy";
                    Assume("chess-diy", "「" + name + "」是 isDiy 的六星棋子，写成自选（diy），不放进商店。",
                        "\"" + name + "\" is a 6★ isDiy chess record, so it was written as a recruit-pool operator (diy), not as a shop piece.");
                }
                else if (Equals(Get(normal, "isDiy"), true))
                    Assume("diy-rarity", "「" + name + "」进了自选声明但不是六星。自选池只要六星，所以写成棋子（chess）。",
                        "\"" + name + "\" is declared for the recruit pool but is not 6★. The pool is 6★ only, so it was written as chess.");
                var bondTable = Table("bonds");
                var listed = (Get(normal, "bonds") as List<object> ?? new List<object>()).Where(b => b is string).Select(b => (string)b).Distinct().ToList();
                var bonds = listed.Where(b => bondTable != null && bondTable.ContainsKey(b)).ToList();
                if (listed.Count > 0 && bonds.Count != listed.Count)
                    Skip(label + "#bonds", "有的盟约在本安装里不存在，那些盟约没有写上。", "Some bonds do not exist in this installation, so those bonds were not written.");
                if (listed.Count == 0)
                {
                    string fallbackBond = Get(Get(Table("config"), "economy"), "fallbackBondId") as string;
                    if (fallbackBond != null && bondTable != null && bondTable.ContainsKey(fallbackBond))
                    {
                        bonds = new List<string> { fallbackBond };
                        Assume("chess-fallback-bond", "没有盟约的棋子写上兜底盟约 " + fallbackBond + "（协防干员），和工作台的干员模板一样。",
                            "A chess record with no bond gets the fallback bond " + fallbackBond + " (协防干员), as the studio's operator template does.");
                    }
                }
                if (bonds.Count == 0)
                {
                    Skip(label, "棋子需要至少一个本安装里存在的盟约，没有导入这个棋子。", "A chess piece needs a bond that exists in this installation, so this piece was not imported.", null, "operators");
                    return;
                }
                var nList = Get(normal, "skills") is List<object> ns && ns.Any(IsObj) ? ns.Where(IsObj).ToList()
                    : IsObj(Get(normal, "skill")) ? new List<object> { Get(normal, "skill") } : new List<object>();
                var eList = Get(elite, "skills") is List<object> es && es.Any(IsObj) ? es.Where(IsObj).ToList()
                    : IsObj(Get(elite, "skill")) ? new List<object> { Get(elite, "skill") } : new List<object>();
                string defN = Get(Get(normal, "skill"), "skillId") as string;
                string defE = Get(Get(elite, "skill"), "skillId") as string ?? defN;
                if (nList.Count == 0 && eList.Count == 0)
                {
                    Skip(label, "没有技能，不能做成棋子，没有导入。", "There is no skill, so this cannot become a piece and was not imported.", null, "operators");
                    return;
                }
                if (FiniteStats(Get(normal, "stats"), null) == null || FiniteStats(Get(elite, "stats"), null) == null)
                {
                    Skip(label, "没有能用的数值（stats），没有导入。", "There are no usable stats, so it was not imported.", null, "operators");
                    return;
                }
                string unitKind = (string)unit["kind"];
                bool declared6 = unitKind == "pack" && rarity == 6 && IsObj(Get(pack, "operators"))
                    && (((Dictionary<string, object>)Get(pack, "operators")).ContainsKey((string)unit["key"])
                        || ((Dictionary<string, object>)Get(pack, "operators")).ContainsKey((string)unit["charId"]));
                if (unitKind == "pack" && declared6)
                    Assume("chess-and-diy", "「" + name + "」既有 chess.json 的棋子，又在 operators 里声明为自选：写成两条记录，棋子一条，自选一条。",
                        "\"" + name + "\" has a chess.json piece and a recruit-pool declaration: two records were written, the piece and the 自选 operator.");
                string stem = System.Text.RegularExpressions.Regex.Replace(
                    System.Text.RegularExpressions.Regex.Replace(basePairId, "^chess_", ""), "_a$", "");
                string charId = Namespaced("char_x", recordNs, stem, seenIds);
                var target = KitShared.M("charId", charId, "label", name);
                if (unitKind == "official") charIds[(string)unit["charId"]] = charId;
                foreach (var k in new HashSet<string>(StringComparer.Ordinal)
                {
                    System.Text.RegularExpressions.Regex.Replace(basePairId, "_a$", "_b"), Get(normal, "chessId") as string, Get(elite, "chessId") as string,
                    System.Text.RegularExpressions.Regex.Replace(basePairId, "_a$", ""),
                })
                {
                    if (!string.IsNullOrEmpty(k)) recordTargets[k] = target;
                }
                if (unitKind == "pack" && !declared6)
                {
                    chessCovered[(string)unit["key"]] = basePairId;
                    charIds[(string)unit["charId"]] = charId;
                    if ((string)unit["key"] != (string)unit["charId"]) charIds[(string)unit["key"]] = charId;
                }
                var binding = BindOfficial(
                    nList.Concat(eList).Select(s => s is Dictionary<string, object> sd && sd.ContainsKey("skillId") ? sd["skillId"] : Get(s, "id")),
                    DefaultOf(nList, defN), @as, tier);
                bool keepIds = binding != null && binding.@ref != null;
                var droppedFields = new HashSet<string>(StringComparer.Ordinal);
                var nSkills = CompileSkillList(nList.Count > 0 ? nList : eList, stem, "", name, keepIds, defN, droppedFields);
                var eSkills = (eList.Count > 0 ? CompileSkillList(eList, stem, "", name, keepIds, defE, droppedFields) : null) ?? nSkills;
                var chess = KitShared.M("tier", tier, "bonds", bonds.Cast<object>().ToList());
                double? Money(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Abs(d) <= Limit("number") ? d : (double?)null;
                if (Get(normal, "price") is double pnRaw && !double.IsNaN(pnRaw) && !double.IsInfinity(pnRaw) && Math.Abs(pnRaw) > Limit("number"))
                    Skip(label + "#price", "price " + JsStr(pnRaw) + " 超出 ±" + JsStr(Limit("number")) + "，没有写进游戏数据。",
                        "price " + JsStr(pnRaw) + " is outside ±" + JsStr(Limit("number")) + ", so it was not written into game data.");
                if (Get(elite, "price") is double peRaw && !double.IsNaN(peRaw) && !double.IsInfinity(peRaw) && Math.Abs(peRaw) > Limit("number"))
                    Skip(label + "#price", "精锐 price " + JsStr(peRaw) + " 超出 ±" + JsStr(Limit("number")) + "，没有写进游戏数据。",
                        "The elite price " + JsStr(peRaw) + " is outside ±" + JsStr(Limit("number")) + ", so it was not written into game data.");
                var priceN = Money(Get(normal, "price"));
                var priceE = Money(Get(elite, "price")) ?? priceN;
                if (priceN != null)
                    chess["price"] = priceN == priceE ? priceN
                        : (object)KitShared.M("normal", priceN.Value, "golden", priceE.Value);
                if (Get(normal, "sellPrice") is double snRaw && !double.IsNaN(snRaw) && !double.IsInfinity(snRaw) && Math.Abs(snRaw) > Limit("number"))
                    Skip(label + "#sellPrice", "sellPrice " + JsStr(snRaw) + " 超出 ±" + JsStr(Limit("number")) + "，没有写进游戏数据。",
                        "sellPrice " + JsStr(snRaw) + " is outside ±" + JsStr(Limit("number")) + ", so it was not written into game data.");
                var sellN = Money(Get(normal, "sellPrice"));
                var sellE = Money(Get(elite, "sellPrice")) ?? sellN;
                if (sellN != null && sellN == sellE) chess["sellPrice"] = sellN;
                else if (sellN != null)
                    Skip(label + "#sellPrice", "普通和精锐的卖价不同，紧凑记录只有一个卖价，用本安装的经济表。",
                        "The normal and elite sell prices differ, and the compact record has one sell price, so the economy table applies.");
                var garrisons = Table("garrisons") ?? new Dictionary<string, object>(StringComparer.Ordinal);
                List<string> GarrisonList(Dictionary<string, object> r) => (Get(r, "garrisonIds") as List<object> ?? new List<object>())
                    .Where(g => g is string).Select(g => (string)g).ToList();
                var gN = GarrisonList(normal);
                var gE = ReferenceEquals(elite, normal) ? gN : GarrisonList(elite);
                var knownN = gN.Where(g => garrisons.ContainsKey(g)).ToList();
                var knownE = gE.Where(g => garrisons.ContainsKey(g)).ToList();
                if (knownN.Count != gN.Count || knownE.Count != gE.Count)
                    Skip(label + "#garrisonIds", "有的驻守效果在本安装里不存在，那些没有写上。", "Some garrison effects do not exist in this installation, so those were not written.");
                if (knownN.Count > 0 || knownE.Count > 0)
                    chess["garrisonIds"] = SameJson(knownN.Cast<object>().ToList(), knownE.Cast<object>().ToList())
                        ? (object)knownN.Cast<object>().ToList()
                        : KitShared.M("normal", knownN.Cast<object>().ToList(), "golden", knownE.Cast<object>().ToList());
                foreach (var k in new[] { "identifier", "shopSortId" })
                    if (IsInteger(Get(normal, k)) && (double)Get(normal, k) >= 0 && (double)Get(normal, k) <= 1e6)
                        chess[k] = Get(normal, k);
                var econ = Get(Table("config"), "economy") as Dictionary<string, object>;
                object econStatus = Get(Get(econ, "chessStatus"), JsStr(tier));
                if (econStatus == null && tier == 7) econStatus = ChessAuthoring.TIER7["status"];
                var statusKeys = new[] { "phase", "level", "skillLevel", "equipLevel" };
                bool StatusDiffers(Dictionary<string, object> r, string quality)
                {
                    var rStatus = Get(r, "status") as Dictionary<string, object>;
                    var eStatus = Get(econStatus, quality) as Dictionary<string, object>;
                    return rStatus != null && eStatus != null
                        && statusKeys.Any(k => !Equals(rStatus.ContainsKey(k) ? rStatus[k] : null, eStatus.ContainsKey(k) ? eStatus[k] : null));
                }
                if (StatusDiffers(normal, "normal") || StatusDiffers(elite, "golden"))
                    Skip(label + "#status", "练度（status）由本安装第 " + JsStr(tier) + " 阶的经济表决定，包里写的不一样，没有照抄。",
                        "The level (status) comes from this installation's tier-" + JsStr(tier) + " economy; the pack's differs and was not copied.");
                if (IsInteger(Get(normal, "upgradeNum")) && IsInteger(Get(econ, "mergeCount")) && !Equals(Get(normal, "upgradeNum"), Get(econ, "mergeCount")))
                    Skip(label + "#upgradeNum", "合成数由经济表决定（" + JsStr(Get(econ, "mergeCount")) + "），包里写的是 " + JsStr(Get(normal, "upgradeNum")) + "，没有照抄。",
                        "The merge count comes from the economy (" + JsStr(Get(econ, "mergeCount")) + "); the pack says " + JsStr(Get(normal, "upgradeNum")) + ", which was not copied.");
                if (Get(normal, "chessType") is string ctype && ctype != "PRESET")
                    Assume("chess-preset", "Forge 的 " + ctype + " 棋子写成 PRESET：新棋子自己就是自己的补位，紧凑记录没有别的类型。",
                        "A Forge " + ctype + " piece was written as PRESET: a new piece is its own stand-in, and the compact record has no other type.");
                if (Equals(Get(normal, "isHidden"), true) || Equals(Get(normal, "visible"), false) && !Equals(Get(normal, "isDiy"), true))
                    chess["hidden"] = true;
                object rawNormalId = Get(normal, "chessId") ?? basePairId;
                object rawEliteId = !ReferenceEquals(elite, normal) ? Get(elite, "chessId")
                    : Get(normal, "upgradeChessId") ?? (rawNormalId is string rn ? System.Text.RegularExpressions.Regex.Replace(rn, "_a$", "_b") : rawNormalId);
                if (rawNormalId is string rnId && rawEliteId is string reId && rnId != reId)
                {
                    chess["ids"] = KitShared.M(
                        "normal", Namespaced("chess_x", recordNs, System.Text.RegularExpressions.Regex.Replace(rnId, "^chess_", ""), seenIds),
                        "elite", Namespaced("chess_x", recordNs, System.Text.RegularExpressions.Regex.Replace(reId, "^chess_", ""), seenIds));
                    recordIds[rnId] = (string)Get(Get(chess, "ids"), "normal");
                    recordIds[reId] = (string)Get(Get(chess, "ids"), "elite");
                    if (Get(normal, "upgradeChessId") is string upId && upId != reId)
                        Skip(label + "#upgradeChessId", "升级目标和精锐棋子 id 不同，升级目标没有照抄。", "The upgrade target differs from the elite chess id, so that target was not copied.");
                }
                Dictionary<string, object> Form(Dictionary<string, object> r, List<object> skillsList)
                {
                    var grid = GridOf(Get(r, "rangeGrid"));
                    if (grid == null)
                        Assume("range", "缺攻击范围，写成 [[0, 0]]。请作者改成真实范围。", "No attack range was found, so it was written as [[0, 0]]. The author should replace it.");
                    var outp = KitShared.M(
                        "stats", FiniteStats(Get(r, "stats"), null),
                        "rangeGrid", grid ?? new List<object> { new List<object> { 0.0, 0.0 } },
                        "skills", skillsList);
                    if (Get(r, "tags") is List<object> tags) outp["tags"] = tags;
                    if (Get(r, "tokens") is List<object> tokList)
                    {
                        var tokens = tokList.Where(id => Table("tokens") != null && Table("tokens").ContainsKey(JsStr(id))).ToList();
                        outp["tokens"] = tokens;
                        foreach (var id in tokList) if (!tokens.Contains(id)) droppedFields.Add("tokens." + JsStr(id));
                    }
                    var trait = CleanTrait(Get(r, "trait"), droppedFields);
                    if (trait != null) outp["trait"] = trait;
                    var talents = CleanTalents(Get(r, "talents"), droppedFields);
                    if (talents != null && talents.Count > 0) outp["talents"] = talents;
                    return outp;
                }
                var forms = KitShared.M("normal", Form(normal, nSkills), "elite", Form(elite, eSkills));
                var named = new HashSet<string>(StringComparer.Ordinal);
                foreach (var r in ReferenceEquals(normal, elite) ? new[] { normal } : new[] { normal, elite })
                {
                    foreach (var kv in r) if (!CHESS_KEEP.Contains(kv.Key) && !Emptyish(kv.Value)) named.Add(kv.Key);
                    object backup = Get(r, "backup");
                    if (!Emptyish(backup) && Truthy(Get(backup, "charId")) && !Equals(Get(backup, "charId"), Get(r, "charId"))) named.Add("backup");
                    if (!Emptyish(Get(r, "workshop"))) named.Add("workshop");
                }
                foreach (var k in droppedFields) named.Add("skills." + k);
                if (named.Count > 0)
                    Skip(label + "#fields", "字段 " + string.Join("、", named.Take(10)) + " 写不进紧凑记录，没有照抄。",
                        "Fields " + string.Join(", ", named.Take(10)) + " do not fit the compact record, so they were not copied.");
                object kit = "generic";
                if (binding != null && binding.@ref != null)
                {
                    kit = KitShared.M("ref", binding.@ref);
                    importedData.Add(label + " kit → " + binding.@ref + "（官方 " + binding.charId + " · official）");
                    rewrittenData.Add(basePairId + " kit → ref " + binding.@ref);
                }
                else
                {
                    string namedKit = new[] { basePairId, System.Text.RegularExpressions.Regex.Replace(basePairId, "_a$", "_b") }
                        .Select(k => "kits/" + k + ".js").FirstOrDefault(f => files.Has(f));
                    genericKits.Add(KitShared.M("label", label, "name", name, "kitPath", namedKit, "reason", binding, "charId", charId));
                    rewrittenData.Add(basePairId + " kit → generic");
                }
                var op = KitShared.M(
                    "op", 1.0, "charId", charId, "name", name, "profession", profession, "subProfessionId", sub,
                    "position", position, "rarity", rarity, "as", @as, "forms", forms, "skills", nSkills, "kit", kit, "chess", chess);
                RecordExtras(normal, null, op);
                if (unitKind == "official")
                {
                    if (InstalledChar(unit["charId"])) op["origin"] = KitShared.M("charId", unit["charId"]);
                    op["art"] = KitShared.M("ref", unit["charId"]);
                }
                if (Get(normal, "base") is string nbase)
                {
                    object source = Get(Table("chess"), nbase);
                    if (IsObj(source))
                    {
                        var origin = KitShared.M("chessId", nbase);
                        if (Truthy(Get(source, "charId"))) origin["charId"] = Get(source, "charId");
                        op["origin"] = origin;
                    }
                    else if (InstalledChar(nbase)) op["origin"] = KitShared.M("charId", nbase);
                    else Skip(label + "#base", "官方来源不存在，没有保留来源引用。", "The official source does not exist; its provenance reference was omitted.");
                }
                var nArt = Get(normal, "assets") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
                var eArt = Get(elite, "assets") as Dictionary<string, object> ?? nArt;
                var exactArt = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var key in new[] { "avatar", "portrait", "spine", "voice", "skillIcon", "subProfIcon" })
                {
                    if (nArt.TryGetValue(key, out var nv) && nv is string ns2 && ns2.Length > 0) exactArt[key] = ns2;
                    if (eArt.TryGetValue(key, out var ev) && ev is string es2 && es2.Length > 0) exactArt[key + "Golden"] = es2;
                }
                if (exactArt.Count > 0)
                {
                    var art = new Dictionary<string, object>(
                        Get(op, "art") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal), StringComparer.Ordinal)
                    { ["assets"] = exactArt };
                    op["art"] = art;
                }
                operators.Add(op);
                importedData.Add(label + " → " + charId + "（" + (@as == "diy" ? "自选 · recruit pool" : "第 " + JsStr(tier) + " 阶棋子 · tier-" + JsStr(tier) + " piece") + "）");
                rewrittenData.Add(basePairId + " → " + charId);
            }

            // ---- mapChessRecords（2259–2281）----------------------------------------------------------

            void MapChessRecords(Dictionary<string, object> records)
            {
                var groups = new Dictionary<string, (List<Dictionary<string, object>> normal, List<Dictionary<string, object>> elite)>(StringComparer.Ordinal);
                var parents = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var kv in records)
                {
                    var rec = kv.Value as Dictionary<string, object>;
                    foreach (var target in new[] { Get(rec, "upgradeChessId") as string, Get(rec, "goldenId") as string })
                        if (!string.IsNullOrEmpty(target) && target != kv.Key) parents[target] = kv.Key;
                }
                foreach (var kv in records)
                {
                    if (!IsObj(kv.Value))
                    {
                        Skip("chess:" + kv.Key, "棋子记录不是对象，没有导入。", "The chess record is not an object, so it was not imported.", null, "operators");
                        continue;
                    }
                    var rec = (Dictionary<string, object>)kv.Value;
                    if (Get(rec, "chessId") != null && !Equals(Get(rec, "chessId"), kv.Key))
                    {
                        Skip("chess:" + kv.Key, "chessId 和键不一致（Forge 也拒这一条），没有导入。", "chessId differs from its key (Forge refuses it too), so it was not imported.", null, "operators");
                        continue;
                    }
                    string parent = parents.TryGetValue(kv.Key, out var p) ? p : null;
                    string basePairId = Get(rec, "baseId") is string b && b.Length > 0 ? b : parent ?? System.Text.RegularExpressions.Regex.Replace(kv.Key, "_b$", "_a");
                    bool golden = Equals(Get(rec, "isGolden"), true)
                        || (Get(rec, "isGolden") == null && (parent != null || kv.Key.EndsWith("_b", StringComparison.Ordinal)));
                    if (!groups.TryGetValue(basePairId, out var g)) groups[basePairId] = g = (new List<Dictionary<string, object>>(), new List<Dictionary<string, object>>());
                    var withId = new Dictionary<string, object>(rec, StringComparer.Ordinal) { ["chessId"] = kv.Key };
                    (golden ? g.elite : g.normal).Add(withId);
                }
                foreach (var kv in groups)
                {
                    var (gNormal, gElite) = kv.Value;
                    if (gNormal.Count > 1 || gElite.Count > 1)
                    {
                        Skip("chess:" + kv.Key, "同一对棋子里有两条普通或两条精锐记录，没有导入。", "The pair has two normal or two elite records, so it was not imported.", null, "operators");
                        continue;
                    }
                    var normal = gNormal.FirstOrDefault() ?? gElite.FirstOrDefault();
                    var elite = gElite.FirstOrDefault() ?? gNormal.FirstOrDefault();
                    if (gNormal.Count == 0 || gElite.Count == 0)
                        Assume("chess-one", "一对棋子只有一条记录时，这一条写进普通和精锐两档。", "A pair with one record uses it for both the normal and the elite form.");
                    MapChessPair(kv.Key, normal, elite);
                }
            }

            // ---- 内容表循环（2285–2342）---------------------------------------------------------------

            void ContentLoop()
            {
                {
                    object doc = null;
                    try { doc = LoadTableFile(files, used, "units"); }
                    catch (ForgeImportError) { throw; }
                    catch { /* 原版吞掉这一处 */ }
                    foreach (var kv in AsMap(doc, "charId"))
                    {
                        if (DANGER_KEYS.Contains(kv.Key) || OfficialUnits().ContainsKey(kv.Key)) continue;
                        packUnitIds[kv.Key] = kv.Key;
                        if (IsObj(kv.Value) && Get(kv.Value, "charId") is string cid && cid.Length > 0) packUnitIds[cid] = kv.Key;
                    }
                }
                declaredContent = Get(pack, "content") is List<object> cl
                    ? cl.Where(n => n is string).Cast<string>().ToList() : new List<string>();
                foreach (var name in new[] { "chess", "units", "items", "enemies", "stages", "waves", "tokens", "bosses", "factions", "garrisons", "bands", "bonds", "effects", "choices", "traits" })
                {
                    object doc;
                    try { doc = LoadTableFile(files, used, name); }
                    catch (ForgeImportError) { throw; }
                    catch
                    {
                        Skip(name + ".json", "这个数据文件读不了，没有导入。", "This data file could not be read, so it was not imported.", null, DropTableFor(name));
                        continue;
                    }
                    if (doc == null)
                    {
                        if (declaredContent.Contains(name))
                            Skip("content:" + name, "content 声明了这个文件，但包里没有对应的 JSON，没有导入。", "content names this file, but the pack has no such JSON, so it was not imported.", null, DropTableFor(name));
                        continue;
                    }
                    var past = NumbersPastBound(doc);
                    if (past.Count > 0)
                    {
                        var shown = past.Take(8).ToList();
                        string tail = past.Count > shown.Count ? " (+" + (past.Count - shown.Count) + ")" : "";
                        Skip(name + ".json#number",
                            "这些数超出 ±" + JsStr(Limit("number")) + "，没有写进游戏数据。写进游戏数据的仍限 ±" + JsStr(Limit("number"))
                            + "：技能 duration、spCost、initSp、maxChargeTime、increment，黑板，属性，price、sellPrice，补丁叶子。"
                            + string.Join("；", shown) + tail,
                            "These numbers are outside ±" + JsStr(Limit("number")) + " and were not written into game data. Values that are written stay within ±"
                            + JsStr(Limit("number")) + ": skill duration, spCost, initSp, maxChargeTime, increment, blackboards, stats, price, sellPrice, and patch leaves. "
                            + string.Join("; ", shown) + tail);
                    }
                    string idField = name == "units" ? "charId" : name == "enemies" ? "key" : name == "chess" ? "chessId" : "id";
                    var map = AsMap(doc, idField);
                    var newChess = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var kv in map)
                    {
                        string id = kv.Key;
                        object rec = kv.Value;
                        if (id == "__proto__" || id == "constructor" || id == "prototype") continue;
                        if (GameplayHandled(name + ":" + id)) continue;
                        var table = Table(name);
                        bool exists = name == "units"
                            ? Table("units") != null && Table("units").ContainsKey(id)
                            : table != null && table.ContainsKey(id);
                        bool declared = overrideKeys.Contains(name + ":" + id);
                        if (exists)
                        {
                            if (!declared)
                            {
                                Skip(name + ":" + id, "这条官方记录没有写进 overrides，按 Forge 的规矩不能默默覆盖，没有导入。", "This official record is not in overrides. Forge refuses a silent replace, so it was not imported.");
                                continue;
                            }
                            if (!PATCH_TABLE.ContainsKey(name) && name != "units")
                            {
                                Skip(name + ":" + id, "这张表对不上我们的补丁文件，没有导入。", "This table does not match a patch file of ours, so it was not imported.");
                                continue;
                            }
                            PatchRecord(name, id, IsObj(rec) ? (Dictionary<string, object>)rec : new Dictionary<string, object>(StringComparer.Ordinal));
                            continue;
                        }
                        if (name == "chess") { newChess[id] = rec; continue; }
                        if (name == "units")
                        {
                            var recObj = IsObj(rec) ? new Dictionary<string, object>((Dictionary<string, object>)rec, StringComparer.Ordinal) : rec;
                            if (IsObj(recObj) && !Truthy(Get(recObj, "charId"))) recObj = new Dictionary<string, object>((Dictionary<string, object>)recObj, StringComparer.Ordinal) { ["charId"] = id };
                            MapOperator(id, recObj);
                            continue;
                        }
                        if (name == "tokens") packTokenIds.Add(id);
                        if (name == "enemies" && IsObj(rec))
                        {
                            var recObj = (Dictionary<string, object>)rec;
                            string enemyBase = Get(recObj, "base") is string eb ? eb : Get(recObj, "special") is string es ? es : "";
                            var enemies = Table("enemies");
                            if (enemyBase.Length == 0 || enemies == null || !enemies.ContainsKey(enemyBase))
                            {
                                Skip("enemies:" + id, "新敌人没有写一个本安装里存在的官方 base（或 special），不能凭空造一套技能，没有导入。",
                                    "A new enemy has no official base (or special) that exists in this installation. A kit was not invented, so it was not imported.");
                                continue;
                            }
                            string eid = Namespaced("enemy_x", recordNs, id, seenIds);
                            enemyIds[id] = eid;
                            var set = new Dictionary<string, object>(StringComparer.Ordinal);
                            if (Get(recObj, "name") is string en && en.Trim().Length > 0) set["name"] = SliceChars(en.Trim(), 60);
                            var stats = FiniteStats(Get(recObj, "stats") ?? recObj, Get(Get(enemies, enemyBase), "stats"));
                            if (stats != null) set["stats"] = stats;
                            var row = KitShared.M("id", eid, "base", enemyBase);
                            if (Get(recObj, "special") is string spc && spc != enemyBase) row["special"] = spc;
                            if (set.Count > 0) row["set"] = set;
                            enemyRecords.Add(row);
                            importedData.Add("enemies:" + id + " → " + eid + " (base " + enemyBase + ")");
                            rewrittenData.Add(id + " → " + eid);
                            continue;
                        }
                        Skip(name + ":" + id,
                            "新记录没有安全的紧凑映射（模式不是 Forge 的表；其他表只自动导入带官方 base 的敌人、干员和成对的棋子，以及已有记录上类型不变的补丁）。",
                            "A new record has no safe compact mapping (Forge has no mode table; other tables only auto-import enemies with an official base, operators, chess pairs, and type-preserving patches of existing records).",
                            null, DropTableFor(name));
                    }
                    if (newChess.Count > 0) MapChessRecords(newChess);
                }
            }

            static string DropTableFor(string name)
                => name == "chess" || name == "units" ? "operators" : name == "garrisons" ? "traits"
                    : name == "bonds" || name == "bands" || name == "items" || name == "tokens" ? name : null;

            bool GameplayHandled(string key) => gameplayHandled.Contains(key);
            readonly HashSet<string> gameplayHandled = new HashSet<string>(StringComparer.Ordinal);

            // ---- 盟约成员合成（2344–2369）-------------------------------------------------------------

            void ApplyBondEdits()
            {
                if (bondEdits.Count == 0) return;
                var bondTable = Table("bonds") ?? new Dictionary<string, object>(StringComparer.Ordinal);
                bool SameList(List<string> a, List<object> b)
                    => b != null && a.Count == b.Count && a.Select((v, i) => Equals(v, b[i])).All(x => x);
                foreach (var kv in bondEdits)
                {
                    if (!(Get(bondTable, kv.Key) is Dictionary<string, object> official)) continue;
                    foreach (var field in new[] { "members", "visibleMembers" })
                    {
                        int idx = patches.FindIndex(op =>
                            Get(op, "op") as string == "set" && Get(op, "file") as string == "bonds" && Get(op, "id") as string == kv.Key
                            && Get(op, "path") is List<object> p && p.Count == 1 && Equals(p[0], field));
                        var existing = idx >= 0 ? (Dictionary<string, object>)patches[idx] : null;
                        List<string> baseList = existing != null && Get(existing, "value") is List<object> ev
                            ? ev.Select(x => JsStr(x)).ToList()
                            : Get(official, field) is List<object> ov ? ov.Select(x => JsStr(x)).ToList() : null;
                        if (baseList == null) continue;
                        var next = baseList.Where(m => !kv.Value.remove.Contains(m)).ToList();
                        foreach (var chessId in kv.Value.add)
                            if (!kv.Value.remove.Contains(chessId) && !next.Contains(chessId)) next.Add(chessId);
                        if (SameList(next, Get(official, field) as List<object>))
                        {
                            if (idx >= 0) patches.RemoveAt(idx);
                        }
                        else if (existing != null) existing["value"] = next.Cast<object>().ToList();
                        else patches.Add(KitShared.M("op", "set", "file", "bonds", "id", kv.Key, "path", new List<object> { field }, "value", next.Cast<object>().ToList()));
                    }
                }
            }

            void RewriteIds()
            {
                foreach (var kv in skillIds) recordIds[kv.Key] = kv.Value;
                for (int i = 0; i < gameplayRecords.Count; i++) gameplayRecords[i] = RewriteForgeIds(gameplayRecords[i], recordIds);
                for (int i = 0; i < operators.Count; i++) operators[i] = RewriteForgeIds(operators[i], recordIds);
                for (int i = 0; i < patches.Count; i++) patches[i] = RewriteForgeIds(patches[i], recordIds);
            }
        }
    }
}
