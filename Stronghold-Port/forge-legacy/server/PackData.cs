using System.Text;
using System.Text.RegularExpressions;

namespace Stronghold.Server
{
    /// <summary>
    /// `shared/workshop.js applyWorkshop` 的**内容文件那一层**（DESIGN §28.3）：把每个包声明的 `content` 文件
    /// （`<packDir>/<file>.json`）并进官方数据，`units` 落进 `data.backups.units`，并留下 `workshopConflicts`
    /// —— 同一个 id 被多个包贡献时丢掉的那几份（「干员冲突兼容」读它）。
    ///
    /// 合并规则逐字照抄：
    ///   * 包按 **id 字典序**合并（与调用方给的顺序无关），小 id 赢；
    ///   * 官方 id 只有在包把 `<file>:<id>` 写进 `overrides` 时才可替换；
    ///   * 覆盖是**字段级补丁**（`mergeRecord`：`OVERRIDE_REPLACE_KEYS` 整段替换、`OVERRIDE_KEYED_LISTS` 按身份键
    ///     逐条合并、`OVERRIDE_UNION_LISTS` 求并集、其余递归），且只能写记录本来就有的字段（闭合世界）；
    ///   * 另一个包已经贡献过的 id 不能再被覆盖（声明了 `overrides` 也不行），输家进 `workshopConflicts`。
    ///
    /// 工程范围：这一层做**内容文件**与包清单里那几格**数据**声明 —— `linkWorkshopStages`（新增地图进模式池 +
    /// `ensureReconModes`）、`mergeWorkshopSupport`（助战池）、`mergeWorkshopOperators`（自选池）、
    /// `stripPackOperators` 的包声明通道、`reconBondMembers`，以及口径数据通道（`variants.json` 的字段级补丁，
    /// DESIGN §28.51）。还没移植的是 `chessLookIssues` 之类的报告（只写日志、不改数据）：包自带的美术在浏览器里
    /// 仍回落原版。
    /// </summary>
    internal sealed class PackData
    {
        static readonly Regex RecordIdRe = new Regex("^[A-Za-z0-9_\\-.:]{1,64}$", RegexOptions.Compiled);

        static readonly HashSet<string> SkipFiles = new HashSet<string>(StringComparer.Ordinal) { "variants" };

        /// <summary>`WORKSHOP_CONTENT_FILES`：包可以贡献的数据文件（`variants` 是口径补丁表，不是记录表）。</summary>
        static readonly HashSet<string> ContentFiles = new HashSet<string>(StringComparer.Ordinal)
        {
            "chess", "units", "items", "enemies", "stages", "waves", "tokens", "bosses",
            "factions", "garrisons", "bands", "bonds", "effects", "choices", "variants",
        };

        // 口径轴表只有一份实现（`shared/variants.js` → `Stronghold.Sim.Variants`）：这一层只查表，不再抄一张。
        static bool IsVariantAxis(string axis) => Stronghold.Sim.Variants.IsVariantAxis(axis);

        static IEnumerable<string> VariantAxisNames()
            => Stronghold.Sim.Variants.VARIANT_AXIS_NAMES.OfType<string>();

        /// <summary>`OVERRIDE_REPLACE_KEYS`：整段替换、不做字段级合并的键（行为 / 结构被当作一个单位读）。</summary>
        static readonly HashSet<string> ReplaceKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "skill", "skills", "trait", "traitBase", "traitOverride", "modules",
            "rangeGrid", "attackRangeGrid", "assets", "diy", "bonds",
        };

        /// <summary>`OVERRIDE_KEYED_LISTS`：条目按身份键合并（键不是位置）。</summary>
        static readonly Dictionary<string, string> KeyedLists = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["talents"] = "index",
            ["talentsBase"] = "index",
            ["talentChanges"] = "talentIndex",
        };

        /// <summary>`OVERRIDE_UNION_LISTS`：裸 id 名册求并集。</summary>
        static readonly HashSet<string> UnionLists = new HashSet<string>(StringComparer.Ordinal) { "members", "visibleMembers" };

        sealed class Pack
        {
            public string Id;
            /// <summary>`pack.json.name`（缺省就是 id）—— 启动日志摘要里的显示名。</summary>
            public string Name;
            public string Dir;
            public List<string> Content = new List<string>();
            public HashSet<string> Overrides = new HashSet<string>(StringComparer.Ordinal);
            /// <summary>本包的内容文件记录（`pack.files`，供 `WorkshopSupport` / `WorkshopOperators` 判断「本包自己新增的」）。</summary>
            public Dictionary<string, Dictionary<string, object>> Files = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            public List<object> Support = new List<object>();
            public Dictionary<string, object> Operators;
            public List<object> Behaviour;
            public bool StripDiyOverlaps;
            // ---- 素材声明（`assets.json` 的合并点）----
            public Dictionary<string, object> Voices;
            public Dictionary<string, object> VoiceLangs;
            public Dictionary<string, object> BondIcons;
            public Dictionary<string, object> ItemIcons;
            public Dictionary<string, object> Fx;
            public Dictionary<string, object> Art;
            public List<object> Skins;
            public Dictionary<string, object> Forms;
            /// <summary>`pack.json.playtest.directToHand`（归一化：去重 + 排序）—— 行为层声明，只用于撞车点名。</summary>
            public List<object> DirectToHand;
            /// <summary>`pack.json.i18n`：语种 → 包内 JSON 路径（给**已有语种**补词条）。</summary>
            public Dictionary<string, object> I18n;
            /// <summary>`pack.json.variants`：口径轴声明（`[{ axis, default }]`）。</summary>
            public List<object> Variants;

            /// <summary>`applyWorkshop` 交给 `workshopSupportEntries` / `workshopOperatorEntries` 的那一份包对象。</summary>
            public Dictionary<string, object> ToDict()
            {
                var files = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in Files) files[kv.Key] = kv.Value;
                var dict = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = Id,
                    ["support"] = Support,
                    ["files"] = files,
                };
                if (Operators != null) dict["operators"] = Operators;
                if (Behaviour != null) dict["behaviour"] = Behaviour;
                if (StripDiyOverlaps) dict["stripDiyOverlaps"] = true;
                return dict;
            }
        }

        /// <summary>合并后的数据（只包含包**碰过**的顶层文件；其余键仍用调用方传进来的那一份）。</summary>
        public readonly Dictionary<string, object> Data;
        /// <summary>`/data/<文件>.json` 要发的合并体（文件名不含 `.json`）→ 序列化后的字节。</summary>
        public readonly Dictionary<string, byte[]> JsonOverrides = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        /// <summary>`data.workshopConflicts`；没有冲突时是 null（一份普通的合并结果不带这个键）。</summary>
        public readonly Dictionary<string, object> Conflicts;
        /// <summary>给启动日志用的一句话。</summary>
        public readonly string Summary;

        PackData(Dictionary<string, object> data, Dictionary<string, object> conflicts, string summary)
        {
            Data = data;
            Conflicts = conflicts;
            Summary = summary;
        }

        /// <summary>
        /// `loadData(dir, { workshopDir })` 的工坊那一半：返回合并后的整份数据（没装包 / 没有包碰过任何文件时
        /// 返回 null，调用方继续用原版）。`baseData` 是官方数据（`data/*.json`，键是文件基名）；包声明了而
        /// 调用方没装进 `baseData` 的文件（例如 C# 模拟不读的 `effects`）按同一目录从磁盘补上。
        /// </summary>
        public static PackData Apply(Dictionary<string, object> baseData, string appDir, ISet<string> onlyIds = null)
        {
            string workshopDir = WorkshopSet.DirFor(appDir);
            if (baseData == null || !Directory.Exists(workshopDir)) return null;

            var packs = LoadPacks(appDir);
            // 按房间物化（`server/roomAssets.js`）：只并这个房间声明的那几个包。裁剪发生在依赖裁决**之后**
            // （`LoadPacks` 已经剔掉被禁 / 被拒的包），所以「声明了一个本机装载失败的包」不会在这里复活它。
            if (onlyIds != null) packs.RemoveAll(p => !onlyIds.Contains(p.Id));
            if (packs.Count == 0) return null;
            packs.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));

            // 官方数据（调用方那一份 + 包碰过但调用方没装的文件）。合并绝不改这一份。
            string dataDir = Path.Combine(appDir, "data");
            var official = new Dictionary<string, object>(baseData, StringComparer.Ordinal);
            foreach (var pack in packs)
            {
                foreach (var file in pack.Content)
                {
                    if (SkipFiles.Contains(file)) continue;
                    string key = file == "units" ? "backups" : file;
                    if (official.ContainsKey(key)) continue;
                    string path = Path.Combine(dataDir, key + ".json");
                    try { official[key] = Stronghold.Sim.Json.Parse(File.ReadAllText(path)); }
                    catch { /* 这个文件本来就没有：包贡献的就是全部 */ }
                }
            }
            // 素材清单（`data/assets.json`）：包自带的语音 / 图标都并进它。
            if (!official.ContainsKey("assets"))
            {
                try { official["assets"] = Stronghold.Sim.Json.Parse(File.ReadAllText(Path.Combine(dataDir, "assets.json"))); }
                catch { /* 没跑过素材流程：这些合并点各自报告后跳过 */ }
            }

            // 顶层容器：`units` 落进 `backups.units`，其余同名。
            //
            // **深拷贝**：`applyWorkshop` 是纯的（它在 `overlayContentFile` 里逐层浅复制，从不在输入上写）。这里必须
            // 守住同一条 —— 调用方的 `baseData` 之后还要当「**不带**工坊叠加的官方数据」用（按房间物化
            // `server/roomAssets.js` 的 `official`），在它身上就地合并会让第二个房间看到第一个房间的包。
            var outData = Stronghold.Sim.Json.Parse(Wire.Stringify(official)) as Dictionary<string, object>
                ?? new Dictionary<string, object>(StringComparer.Ordinal);

            var contributors = new Dictionary<string, string>(StringComparer.Ordinal); // "<file>:<id>" → pack id
            var lost = new Dictionary<string, Dictionary<string, (string Winner, List<object> Alts)>>(StringComparer.Ordinal);
            var touched = new HashSet<string>(StringComparer.Ordinal);
            // `report.added` 的插入序（`linkWorkshopStages` 在排序**之前**读它）。
            var addedByFile = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            // 报告类（`report.looks` / `report.traitGrants`）：包贡献的 chess / enemies 记录（用于「没有模型」与
            // 「特质授予的盟约写歪了」两条只读点名通道 —— 装上了却静默无效是最坏的失败形态）。
            var looked = new List<(string Pack, string Id, Dictionary<string, object> Rec)>();
            var lookedEnemies = new List<(string Pack, string Id, Dictionary<string, object> Rec)>();
            // `report.errors`：被拒绝 / 撞车的贡献（`server/data.js` 逐条 `[workshop] <pack>: <reason>` 打出来）。
            // 只写日志、不改数据 —— 输的一方必须看到一行字，否则他会以为自己那份生效了。
            var reportErrors = new List<object>();
            // `applyWorkshop` 的 report（`shared/workshop.js`）：启动日志那句摘要就是 `workshopSummary(report)`。
            var report = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["packs"] = new List<object>(),
                ["errors"] = reportErrors,
            };
            void AddError(string packId, string file, string id, string code, string definedBy, string reason)
            {
                var entry = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["pack"] = packId,
                    ["file"] = file,
                    ["id"] = id,
                    ["code"] = code,
                    ["reason"] = reason,
                };
                if (definedBy != null) entry["definedBy"] = definedBy;
                reportErrors.Add(entry);
            }

            foreach (var pack in packs)
            {
                // `report.packs`：每个装载的包一条（连"什么都没带"的包也在），`files` 记按文件的增 / 覆盖条数。
                var packFiles = new Dictionary<string, object>(StringComparer.Ordinal);
                ((List<object>)report["packs"]).Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = pack.Id,
                    ["name"] = pack.Name,
                    ["files"] = packFiles,
                });
                void CountFile(string file, string kind)
                {
                    var entry = packFiles.TryGetValue(file, out var rawEntry) && rawEntry is Dictionary<string, object> d
                        ? d : null;
                    if (entry == null)
                    {
                        entry = new Dictionary<string, object>(StringComparer.Ordinal) { ["added"] = 0.0, ["overridden"] = 0.0 };
                        packFiles[file] = entry;
                    }
                    entry[kind] = (double)entry[kind] + 1;
                }
                foreach (var file in pack.Content)
                {
                    if (file == "variants")
                    {
                        // 口径数据通道（`normalizeVariantDataFile`）：存的不是记录，是 `axis → file → id → patch`。
                        if (!TryReadVariantFile(pack, out var variantTables)) continue;
                        pack.Files["variants"] = variantTables;
                        continue;
                    }
                    if (!TryReadRecords(pack, file, out var records)) continue;
                    pack.Files[file] = records;
                    var container = Container(outData, file, true);
                    var original = Container(official, file, false);
                    touched.Add(file == "units" ? "backups" : file);

                    foreach (var kv in records)
                    {
                        string id = kv.Key;
                        var rec = kv.Value as Dictionary<string, object>;
                        if (rec == null) continue;
                        string key = file + ":" + id;
                        if (contributors.TryGetValue(key, out var holder))
                        {
                            AddError(pack.Id, file, id, "PACK_ID_COLLISION", holder,
                                "\"" + id + "\" is already contributed by pack \"" + holder + "\" — the pack with the "
                                + "smaller id keeps it (DESIGN §28.3). Rename this record, or let \"" + holder + "\" drop it; "
                                + "an \"overrides\" entry does not win against another pack");
                            // 输家的那一份仍要成形（覆盖官方 id 的补丁要并到官方记录上），供玩家自己挑。
                            var officialRec = original != null && original.TryGetValue(id, out var rawOfficial)
                                ? rawOfficial as Dictionary<string, object> : null;
                            var candidate = officialRec != null ? MergeRecord(officialRec, rec) : rec;
                            if (!lost.TryGetValue(file, out var byId))
                                lost[file] = byId = new Dictionary<string, (string, List<object>)>(StringComparer.Ordinal);
                            if (!byId.TryGetValue(id, out var entry))
                                byId[id] = entry = (holder, new List<object>());
                            entry.Item2.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["pack"] = pack.Id,
                                ["record"] = candidate,
                            });
                            continue;
                        }
                        bool exists = container.TryGetValue(id, out var priorRaw);
                        if (exists && !pack.Overrides.Contains(key))
                        {
                            // OFFICIAL_ID_COLLISION：没声明 overrides，保留官方那一份
                            AddError(pack.Id, file, id, "OFFICIAL_ID_COLLISION", "official",
                                "\"" + id + "\" already exists in the official data — add \"" + file + ":" + id
                                + "\" to pack.json overrides to replace it");
                            continue;
                        }
                        if (exists)
                        {
                            var prior = priorRaw as Dictionary<string, object>;
                            if (prior == null) continue;
                            if (UnknownOverrideKeys(prior, rec) is { } unknown && unknown.Count > 0)
                            {
                                // UNKNOWN_OVERRIDE_FIELD：闭合世界
                                AddError(pack.Id, file, id, "UNKNOWN_OVERRIDE_FIELD", "official",
                                    "the override of \"" + id + "\" names " + string.Join(", ", unknown.Select(k => "\"" + k + "\""))
                                    + ", which the record does not have — an override may only change fields that exist "
                                    + "(add the record under a new id to invent one)");
                                continue;
                            }
                            container[id] = MergeRecord(prior, rec);
                            CountFile(file, "overridden");
                        }
                        else
                        {
                            container[id] = rec;
                            CountFile(file, "added");
                            if (!addedByFile.TryGetValue(file, out var addedIds))
                                addedByFile[file] = addedIds = new List<string>();
                            addedIds.Add(id);
                        }
                        // 报告只收**被接受**的贡献（撞 id 的输家与没声明的覆盖同 JS 一样不算）。
                        if (file == "chess") looked.Add((pack.Id, id, rec));
                        else if (file == "enemies") lookedEnemies.Add((pack.Id, id, rec));
                        contributors[key] = pack.Id;
                    }
                }
            }

            // 口径数据通道（DESIGN §28.51）：必须在**所有包**的内容都并完之后 —— 它的目标可以是另一个包贡献的
            // 记录；也必须在 `linkWorkshopStages` 之前 —— 那一步读被补丁改过的记录本身。
            MergeVariantPatches(outData, packs, touched);

            // 包新增的地图进模式池（`linkWorkshopStages`）：改写 `config.modes[*].stages`，重构模式的池只认本包声明的地图。
            if (LinkWorkshopStages(outData, addedByFile)) touched.Add("config");
            // 素材表（`assets.json`）：语音（默认配音 + 其它配音）、盟约图标、装备图标、外观、扁平图标、时装、形态、静态相位。
            // 这里的顺序 = `applyWorkshop` 的顺序，`report.errors` 的次序就是日志里那几行的次序。
            if (MergeVoices(outData, packs, report)) touched.Add("assets");
            if (MergeBondIcons(outData, packs, AddError, report)) touched.Add("assets");
            if (MergeItemIcons(outData, packs, AddError, report)) touched.Add("assets");
            if (MergeArt(outData, packs, AddError, report)) touched.Add("assets");
            if (MergeFlatArt(outData, packs, AddError, report)) touched.Add("assets");
            if (MergeSkins(outData, packs, AddError, report)) touched.Add("assets");
            if (MergeForms(outData, packs, AddError, report)) touched.Add("assets");
            if (MergeFx(outData, packs, report)) touched.Add("assets");
            // 助战池（`mergeWorkshopSupport`）与自选池（`mergeWorkshopOperators`）。
            if (MergeSupport(outData, packs, report)) touched.Add("support");
            if (MergeOperators(outData, packs, report)) touched.Add("backups");
            // `reconBondMembers`：重构盟约（`recon_<官方 id>`）的成员表按**棋子自己的 `bonds`** 重算 —— 别的包新增、
            // 却带着同一条官方盟约的干员也必须进名册（否则加成给了他们，名册里却没有）。只认 `recon_` 前缀。
            RecomputeReconBondMembers(outData);
            // 包自己声明「把做成棋子的干员从自选池摘掉」（`stripDiyOverlaps` / behaviour diyPoolOverlap=strip）。
            if (StripDeclaredOperators(outData, packs, report)) touched.Add("backups");
            // 试玩名单（`playtest.directToHand`）撞车：与其它面同一条 —— 包 id 小者赢，输家点名。
            var playtestPacks = packs.Select(p => (object)new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = p.Id,
                ["playtest"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["directToHand"] = p.DirectToHand ?? new List<object>(),
                },
            }).ToList();
            var playtestIndex = Stronghold.Sim.WorkshopI18nVoice.WorkshopPlaytestIndex(playtestPacks);
            if (playtestIndex.TryGetValue("errors", out var rawPlaytestErrors) && rawPlaytestErrors is List<object> playtestErrors)
            {
                foreach (var item in playtestErrors)
                {
                    if (!(item is Dictionary<string, object> playtestError)) continue;
                    AddError(Get(playtestError, "pack") as string, "playtest", Get(playtestError, "id") as string,
                        Get(playtestError, "code") as string, Get(playtestError, "definedBy") as string,
                        Get(playtestError, "reason") as string);
                }
            }
            // 报告类（只读）：包贡献的干员 / 怪物「没有模型」与「特质授予的盟约写歪了」两条点名通道 ——
            // 游戏自己不会报错（画成贴纸 / 什么都不发生），所以这两行日志往往是唯一的线索。
            var issueReport = ReportWorkshopIssues(outData, looked, lookedEnemies);
            var issueLines = issueReport.Lines;
            report["looks"] = issueReport.Looks;
            report["traitGrants"] = issueReport.TraitGrants;
            string summary = Stronghold.Sim.WorkshopSummary.Line(report);
            // `server/data.js` 的打印次序：摘要 → `report.errors` → `report.looks` → `report.traitGrants`。
            void PrintReports()
            {
                foreach (var entry in reportErrors)
                {
                    var dict = (Dictionary<string, object>)entry;
                    Console.Error.WriteLine("[workshop] " + dict["pack"] + ": " + dict["reason"]);
                }
                foreach (var line in issueLines) Console.Error.WriteLine(line);
            }
            // 只装了素材 / 助战 / 自选池的包也会走到这里；一条都没并进去时仍按原版处理（报告照样打）。
            if (touched.Count == 0)
            {
                Console.WriteLine($"[workshop] applied {packs.Count} pack(s): {summary}");
                PrintReports();
                return null;
            }

            // 冲突索引（`data.workshopConflicts`）：赢家那一份从合并结果里取，放在最前面。
            Dictionary<string, object> conflicts = null;
            foreach (var fileKv in lost)
            {
                foreach (var idKv in fileKv.Value)
                {
                    var container = Container(outData, fileKv.Key, false);
                    if (container == null || !container.TryGetValue(idKv.Key, out var winnerRaw)) continue;
                    if (!(winnerRaw is Dictionary<string, object> winnerRec)) continue;
                    if (conflicts == null) conflicts = new Dictionary<string, object>(StringComparer.Ordinal);
                    if (!conflicts.TryGetValue(fileKv.Key, out var byFile))
                        conflicts[fileKv.Key] = byFile = new Dictionary<string, object>(StringComparer.Ordinal);
                    var packsList = new List<object>
                    {
                        new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["pack"] = idKv.Value.Winner,
                            ["record"] = winnerRec,
                        },
                    };
                    packsList.AddRange(idKv.Value.Alts);
                    ((Dictionary<string, object>)byFile)[idKv.Key] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["winner"] = idKv.Value.Winner,
                        ["packs"] = packsList,
                    };
                }
            }

            var result = new PackData(outData, conflicts, summary);
            // JS 的合并结果里 `workshopConflicts` 就是数据本身的一个键（`out.workshopConflicts = index`）：对局的
            // `room.conflict` 检查读它，按房间物化的数据也带着它。没有冲突时不加这个键（逐字节同从前）。
            if (conflicts != null) outData["workshopConflicts"] = conflicts;
            foreach (var name in touched)
            {
                if (!outData.TryGetValue(name, out var value)) continue;
                result.JsonOverrides[name] = Encoding.UTF8.GetBytes(Wire.Stringify(value));
            }
            Console.WriteLine($"[workshop] applied {packs.Count} pack(s): {result.Summary}");
            PrintReports();
            return result;
        }

        /// <summary>
        /// `buildWorkshopI18nFiles` + `workshopI18nFiles`：`/i18n/&lt;lang&gt;.json` 要送出的合并体 ——
        /// 包给**已有语种**补词条，已有键**绝不覆盖**（官方译文永远赢），只有官方没有的键才加进去；
        /// 没有包声明的语种不在这张表里（请求落回普通静态路径，装普通与从前逐字节相同）。
        /// 语种之间按包 id 排序先到先得。
        /// </summary>
        public static Dictionary<string, byte[]> BuildI18nOverrides(string appDir)
        {
            var output = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            string workshopDir = WorkshopSet.DirFor(appDir);
            if (!Directory.Exists(workshopDir)) return output;

            var picks = new Dictionary<string, (Pack Pack, string Rel)>(StringComparer.Ordinal);
            foreach (var pack in LoadPacks(appDir).OrderBy(p => p.Id, StringComparer.Ordinal))
            {
                if (pack.I18n == null) continue;
                foreach (var lang in pack.I18n.Keys.OrderBy(k => k, StringComparer.Ordinal))
                {
                    if (picks.ContainsKey(lang)) continue; // 包 id 小的赢
                    if (pack.I18n[lang] is string rel && rel.Length > 0) picks[lang] = (pack, rel);
                }
            }

            foreach (var lang in picks.Keys.OrderBy(k => k, StringComparer.Ordinal))
            {
                var (pack, rel) = picks[lang];
                var entries = ReadJsonObject(Path.Combine(pack.Dir, rel.Replace('/', Path.DirectorySeparatorChar)));
                if (entries == null)
                {
                    Console.Error.WriteLine($"[workshop] i18n {pack.Id}/{lang}: \"{rel}\" is not a readable JSON object");
                    continue;
                }
                bool bad = entries.Any(kv => kv.Key.Length == 0 || kv.Key.StartsWith("_", StringComparison.Ordinal) || !(kv.Value is string));
                if (bad)
                {
                    Console.Error.WriteLine($"[workshop] i18n {pack.Id}/{lang}: entries must map a non-\"_\", non-empty key to a string");
                    continue;
                }
                var merged = ReadJsonObject(Path.Combine(appDir, "public", "i18n", lang + ".json"))
                    ?? new Dictionary<string, object>(StringComparer.Ordinal);
                var next = new Dictionary<string, object>(merged, StringComparer.Ordinal);
                foreach (var key in entries.Keys.OrderBy(k => k, StringComparer.Ordinal))
                {
                    if (next.TryGetValue(key, out var official) && official is string) continue; // 已有键绝不覆盖
                    next[key] = entries[key];
                }
                output[lang] = Encoding.UTF8.GetBytes(Wire.Stringify(next));
            }
            return output;
        }

        static Dictionary<string, object> ReadJsonObject(string path)
        {
            try { return Stronghold.Sim.Json.Parse(File.ReadAllText(path)) as Dictionary<string, object>; }
            catch { return null; }
        }

        /// <summary>
        /// 读一遍工坊目录：`pack.json` 能解析、且过了装载期依赖裁决（`shared/workshop.js adjudicatePackGraph`）的包都算
        /// 装载过的包（只有素材 / i18n / 助战声明的也一样）。被拒绝的包**一个字节都不并**（JS 在 `server/index.js`
        /// 的同一个裁剪点把它移出 `loadedForPayloads.packs`）。
        /// </summary>
        static List<Pack> LoadPacks(string appDir)
        {
            // 读的是 `loadWorkshop` 交给合并层的那一份：归一化清单（`normalizePackManifest` 的输出）+ 通过
            // 形状层 / 启用闸门 / 声明判据 / 依赖裁决之后仍在装载集合里的包。原文与归一化在排序 / 去重 /
            // 缺省上不同，两边必须读同一份，否则「装上了但合并规则跟 JS 不一样」。
            var packs = new List<Pack>();
            foreach (var entry in WorkshopSet.LoadedPacks(appDir))
            {
                var manifest = entry.Manifest;
                var pack = new Pack
                {
                    Id = entry.Id,
                    Name = AccountUtil.S(manifest, "name") ?? entry.Id,
                    Dir = entry.Dir,
                };
                var content = AccountUtil.A(manifest.TryGetValue("content", out var rawContent) ? rawContent : null);
                if (content != null)
                    foreach (var item in content.OfType<string>()) pack.Content.Add(item);
                var overrides = AccountUtil.A(manifest.TryGetValue("overrides", out var rawOverrides) ? rawOverrides : null);
                if (overrides != null)
                    foreach (var item in overrides.OfType<string>()) pack.Overrides.Add(item);
                var support = AccountUtil.A(manifest.TryGetValue("support", out var rawSupport) ? rawSupport : null);
                if (support != null) pack.Support = support;
                pack.Operators = AccountUtil.D(manifest.TryGetValue("operators", out var rawOperators) ? rawOperators : null);
                pack.Behaviour = AccountUtil.A(manifest.TryGetValue("behaviour", out var rawBehaviour) ? rawBehaviour : null);
                pack.StripDiyOverlaps = manifest.TryGetValue("stripDiyOverlaps", out var rawStrip) && rawStrip is bool strip && strip;
                pack.Voices = AccountUtil.D(manifest.TryGetValue("voices", out var rawVoices) ? rawVoices : null);
                pack.VoiceLangs = AccountUtil.D(manifest.TryGetValue("voiceLangs", out var rawVoiceLangs) ? rawVoiceLangs : null);
                // CDN 语音里取不到的那几条从语音表里摘掉（`dropFailedVoiceCdnFiles`）：留给客户端一条永远 404 的
                // 静音台词，不如让它回落到默认配音 —— 装载期已经逐条 warn 点名了原因。
                pack.Voices = VoiceCdn.FilterVoices(pack.Id, pack.Voices);
                pack.VoiceLangs = VoiceCdn.FilterVoiceLangs(pack.Id, pack.VoiceLangs);
                pack.BondIcons = AccountUtil.D(manifest.TryGetValue("bondIcons", out var rawBondIcons) ? rawBondIcons : null);
                pack.ItemIcons = AccountUtil.D(manifest.TryGetValue("itemIcons", out var rawItemIcons) ? rawItemIcons : null);
                pack.Fx = AccountUtil.D(manifest.TryGetValue("fx", out var rawFx) ? rawFx : null);
                pack.Art = AccountUtil.D(manifest.TryGetValue("art", out var rawArt) ? rawArt : null);
                pack.Skins = AccountUtil.A(manifest.TryGetValue("skins", out var rawSkins) ? rawSkins : null);
                pack.Forms = AccountUtil.D(manifest.TryGetValue("forms", out var rawForms) ? rawForms : null);
                if (manifest.TryGetValue("playtest", out var rawPlaytest) && rawPlaytest is Dictionary<string, object> playtest)
                    pack.DirectToHand = AccountUtil.A(playtest.TryGetValue("directToHand", out var rawHand) ? rawHand : null);
                pack.I18n = AccountUtil.D(manifest.TryGetValue("i18n", out var rawI18n) ? rawI18n : null);
                // 口径声明已经是归一化后的 decl（`shared/variants.js parseVariantsDecl` 的输出：按轴名排序的
                // `{ axis, default, name?, desc? }`）。裁掉它的包在形状层就被拒了，这里不再重新解析。
                if (manifest.TryGetValue("variants", out var rawVariants) && rawVariants is List<object> variantsDecl)
                    pack.Variants = variantsDecl;
                packs.Add(pack); // 只有素材 / 助战 / 自选池声明的包也是装载过的包（只是不碰内容文件）
            }
            return packs;
        }

        /// <summary>
        /// 读并校验一个内容文件（`normalizeContentFile` 的非 `variants` 分支）：记录表必须是对象、key 过 id 判据、
        /// 记录是对象、`ID_FIELD_BY_FILE` 那个字段若写了必须等于 key。任何一条不合格就整份文件跳过（JS 同）。
        /// </summary>
        static bool TryReadRecords(Pack pack, string file, out Dictionary<string, object> records)
        {
            records = null;
            string path = Path.Combine(pack.Dir, file + ".json");
            object parsed;
            try { parsed = Stronghold.Sim.Json.Parse(File.ReadAllText(path)); }
            catch (Exception e)
            {
                Console.Error.WriteLine($"[workshop] {pack.Id}: {file}.json unreadable ({e.Message})");
                return false;
            }
            var table = parsed as Dictionary<string, object>;
            if (table == null)
            {
                Console.Error.WriteLine($"[workshop] {pack.Id}: {file}.json must be a JSON object of {{ id: record }}");
                return false;
            }
            string idField = IdField(file);
            var ok = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in table)
            {
                if (!RecordIdRe.IsMatch(kv.Key))
                {
                    Console.Error.WriteLine($"[workshop] {pack.Id}: {file}.json key \"{kv.Key}\" is not a valid id");
                    return false;
                }
                if (!(kv.Value is Dictionary<string, object> rec))
                {
                    Console.Error.WriteLine($"[workshop] {pack.Id}: {file}.json[\"{kv.Key}\"] must be a JSON object");
                    return false;
                }
                if (idField != null && rec.TryGetValue(idField, out var idValue) && !Equals(idValue, kv.Key))
                {
                    Console.Error.WriteLine($"[workshop] {pack.Id}: {file}.json[\"{kv.Key}\"].{idField} does not equal the key");
                    return false;
                }
                ok[kv.Key] = rec;
            }
            if (ok.Count == 0)
            {
                Console.Error.WriteLine($"[workshop] {pack.Id}: {file}.json has no records");
                return false;
            }
            records = ok;
            return true;
        }

        /// <summary>
        /// 读并校验一个包的 `variants.json`（`normalizeVariantDataFile`）：形状是
        /// `{ "&lt;axis&gt;": { "&lt;file&gt;": { "&lt;id&gt;": patch } } }` —— 轴名必须在这张闭枚举表里，文件必须是
        /// `isOverridableContentFile`（`variants` 自己不算），记录 id 过判据，补丁是非空对象。任何一条不合格整份跳过（JS 同）。
        /// </summary>
        static bool TryReadVariantFile(Pack pack, out Dictionary<string, object> tables)
        {
            tables = null;
            string path = Path.Combine(pack.Dir, "variants.json");
            if (!File.Exists(path))
            {
                Console.Error.WriteLine($"[workshop] {pack.Id}: variants.json is declared in pack.json but missing");
                return false;
            }
            object parsed;
            try { parsed = Stronghold.Sim.Json.Parse(File.ReadAllText(path)); }
            catch (Exception e)
            {
                Console.Error.WriteLine($"[workshop] {pack.Id}: variants.json unreadable ({e.Message})");
                return false;
            }
            if (!(parsed is Dictionary<string, object> root) || root.Count == 0)
            {
                Console.Error.WriteLine($"[workshop] {pack.Id}: variants.json must be a non-empty object of {{ axis: {{ file: {{ id: patch }} }} }}");
                return false;
            }
            var result = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var axisKv in root)
            {
                if (!IsVariantAxis(axisKv.Key))
                {
                    Console.Error.WriteLine($"[workshop] {pack.Id}: variants.json[\"{axisKv.Key}\"] is not an axis ({string.Join(", ", VariantAxisNames())})");
                    return false;
                }
                if (!(axisKv.Value is Dictionary<string, object> byFile) || byFile.Count == 0)
                {
                    Console.Error.WriteLine($"[workshop] {pack.Id}: variants.json[\"{axisKv.Key}\"] must name at least one data file");
                    return false;
                }
                var files = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var fileKv in byFile)
                {
                    if (fileKv.Key == "variants" || !ContentFiles.Contains(fileKv.Key))
                    {
                        Console.Error.WriteLine($"[workshop] {pack.Id}: variants.json[\"{axisKv.Key}\"][\"{fileKv.Key}\"] is not an overridable data file");
                        return false;
                    }
                    if (!(fileKv.Value is Dictionary<string, object> records) || records.Count == 0)
                    {
                        Console.Error.WriteLine($"[workshop] {pack.Id}: variants.json[\"{axisKv.Key}\"][\"{fileKv.Key}\"] must patch at least one record");
                        return false;
                    }
                    var okRecords = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var recKv in records)
                    {
                        if (!RecordIdRe.IsMatch(recKv.Key))
                        {
                            Console.Error.WriteLine($"[workshop] {pack.Id}: variants.json[\"{axisKv.Key}\"][\"{fileKv.Key}\"] key \"{recKv.Key}\" is not a valid record id");
                            return false;
                        }
                        if (!(recKv.Value is Dictionary<string, object> patch) || patch.Count == 0)
                        {
                            Console.Error.WriteLine($"[workshop] {pack.Id}: variants.json[\"{axisKv.Key}\"][\"{fileKv.Key}\"][\"{recKv.Key}\"] must be a non-empty patch object");
                            return false;
                        }
                        okRecords[recKv.Key] = patch;
                    }
                    files[fileKv.Key] = okRecords;
                }
                result[axisKv.Key] = files;
            }
            tables = result;
            return true;
        }

        /// <summary>
        /// `applyVariantDataPatches`：把每个包的 `variants.json` 合到**已经并完**的数据上。一条记录都不新增 ——
        /// 只给**已经存在**的记录写字段级补丁（目标不存在 / 补丁写了记录没有的键 ⇒ 点名拒绝并跳过）。
        ///
        /// 生效条件：该轴在 `mergeVariantDecls` 里落到**这个包**（包 id 字典序小的赢）；别的包的轴赢了 ⇒ 这个包的
        /// 那张表不应用。落点与 `content` 同一张表（`units` 进 `backups.units`），逐层浅复制，`data/*.json` 不动。
        /// </summary>
        static int MergeVariantPatches(Dictionary<string, object> data, List<Pack> packs, HashSet<string> touched,
            Dictionary<string, object> report = null)
        {
            var sorted = new List<Pack>(packs);
            sorted.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            var patches = report != null && report.TryGetValue("variantPatches", out var existing) && existing is List<object> list
                ? list : new List<object>();
            if (report != null) report["variantPatches"] = patches;
            void AddError(string packId, string file, string id, string code, string definedBy, string reason)
            {
                if (!(report != null && report.TryGetValue("errors", out var rawErrors) && rawErrors is List<object> errors)) return;
                var entry = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["pack"] = packId, ["file"] = file, ["id"] = id, ["code"] = code, ["reason"] = reason,
                };
                if (definedBy != null) entry["definedBy"] = definedBy;
                errors.Add(entry);
            }
            // 轴 → 赢了那个轴的包 id（不是选项名：两个包可以声明同一个选项，只有赢家的表生效）。
            var won = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var pack in sorted)
            {
                if (pack.Variants == null) continue;
                foreach (var raw in pack.Variants)
                {
                    if (!(raw is Dictionary<string, object> entry)) continue;
                    if (!(entry.TryGetValue("axis", out var rawAxis) && rawAxis is string axis && IsVariantAxis(axis))) continue;
                    if (!won.ContainsKey(axis)) won[axis] = pack.Id;
                }
            }

            int applied = 0;
            foreach (var pack in sorted)
            {
                if (!pack.Files.TryGetValue("variants", out var rawTables) || !(rawTables is Dictionary<string, object> tables)) continue;
                foreach (var axisKv in tables)
                {
                    string axis = axisKv.Key;
                    if (!(axisKv.Value is Dictionary<string, object> byFile)) continue;
                    string own = Stronghold.Sim.Variants.VariantValue(pack.Variants, axis);
                    if (own == null)
                    {
                        AddError(pack.Id, "variants", axis, "VARIANTS_UNDECLARED_AXIS", null,
                            "variants.json patches the 口径 axis \"" + axis + "\", but pack.json does not declare that axis — "
                            + "a table whose axis nobody declared is never applied, so it is refused instead of silently ignored "
                            + "(add { \"axis\": \"" + axis + "\", \"default\": \"<option>\" } to pack.json.variants)");
                        continue;
                    }
                    won.TryGetValue(axis, out var holder);
                    if (holder != pack.Id)
                    {
                        patches.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["pack"] = pack.Id, ["axis"] = axis, ["option"] = own, ["status"] = "overridden",
                            ["lostTo"] = holder,
                            ["reason"] = "pack \"" + (holder ?? "(none)") + "\" declares the 口径 axis \"" + axis
                                + "\" and wins it (the smaller pack id wins, DESIGN §28.3) — this pack's table for that axis is not applied",
                        });
                        continue;
                    }
                    foreach (var fileKv in byFile)
                    {
                        string file = fileKv.Key;
                        if (!(fileKv.Value is Dictionary<string, object> records)) continue;
                        var container = VariantTarget(data, file);
                        int fileApplied = 0;
                        foreach (var recKv in records)
                        {
                            if (!container.TryGetValue(recKv.Key, out var rawTarget) || !(rawTarget is Dictionary<string, object> target))
                            {
                                AddError(pack.Id, file, recKv.Key, "VARIANTS_TARGET_MISSING", null,
                                    "variants.json patches \"" + file + ":" + recKv.Key + "\", which is not in the merged data — "
                                    + "the 口径 data channel can only give an EXISTING record another set of values; add the record "
                                    + "with content (\"" + file + "\") for a new id, or with overrides (\"" + file + ":" + recKv.Key
                                    + "\") to replace an official one");
                                continue;
                            }
                            var patch = recKv.Value as Dictionary<string, object>;
                            if (UnknownOverrideKeys(target, patch) is { } unknown && unknown.Count > 0)
                            {
                                AddError(pack.Id, file, recKv.Key, "VARIANTS_UNKNOWN_KEY", "the record it patches",
                                    "variants.json[\"" + axis + "\"][\"" + file + "\"][\"" + recKv.Key + "\"] names "
                                    + string.Join(", ", unknown.Select(k => "\"" + k + "\""))
                                    + ", which the record it patches does not have — a 口径 patch may only change keys that exist "
                                    + "(the same closed world as an \"overrides\" entry)");
                                continue;
                            }
                            container[recKv.Key] = MergeRecord(target, patch);
                            fileApplied++;
                            applied++;
                            patches.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["pack"] = pack.Id, ["axis"] = axis, ["option"] = own, ["status"] = "applied",
                                ["file"] = file, ["id"] = recKv.Key,
                                ["keys"] = patch != null ? patch.Keys.OrderBy(k => k, StringComparer.Ordinal).Cast<object>().ToList() : new List<object>(),
                            });
                        }
                        if (fileApplied > 0) touched.Add(file == "units" ? "backups" : file);
                    }
                }
            }
            return applied;
        }

        /// <summary>
        /// 补丁落点（`OVERLAY_TARGET_BY_FILE` + 逐层浅复制）：只复制这条路径上的每一层，写完挂回去，
        /// 路径之外的同层兄弟与 `data/*.json` 原样不动。
        /// </summary>
        static Dictionary<string, object> VariantTarget(Dictionary<string, object> data, string file)
        {
            string[] path = file == "units" ? new[] { "backups", "units" } : new[] { file };
            var owner = data;
            for (int i = 0; i < path.Length - 1; i++)
            {
                var inner = owner.TryGetValue(path[i], out var raw) && raw is Dictionary<string, object> dict
                    ? new Dictionary<string, object>(dict, StringComparer.Ordinal)
                    : new Dictionary<string, object>(StringComparer.Ordinal);
                owner[path[i]] = inner;
                owner = inner;
            }
            string leaf = path[path.Length - 1];
            var prior = owner.TryGetValue(leaf, out var rawLeaf) && rawLeaf is Dictionary<string, object> leafDict
                ? new Dictionary<string, object>(leafDict, StringComparer.Ordinal)
                : new Dictionary<string, object>(StringComparer.Ordinal);
            owner[leaf] = prior;
            return prior;
        }

        /// <summary>
        /// `report.looks` + `report.traitGrants`：包贡献的干员 / 怪物能不能真的渲染成模型，以及特质授予的盟约
        /// 是否指向本机有的盟约。两条都是**只读点名**（不拒包、不改数据）—— 它们的失败方向是「装了但静默无效」。
        /// 必须在 `MergeArt` 之后跑：包自带模型接上之后警告自然消失。
        /// </summary>
        sealed class IssueReport
        {
            public readonly List<string> Lines = new List<string>();
            public readonly List<object> Looks = new List<object>();
            public readonly List<object> TraitGrants = new List<object>();
        }

        static IssueReport ReportWorkshopIssues(Dictionary<string, object> data,
            List<(string Pack, string Id, Dictionary<string, object> Rec)> looked,
            List<(string Pack, string Id, Dictionary<string, object> Rec)> lookedEnemies)
        {
            var report = new IssueReport();
            var lines = report.Lines;
            var assets = data.TryGetValue("assets", out var rawAssets) ? rawAssets as Dictionary<string, object> : null;

            // 干员：`assets.spine`（或 `charId`）必须是合并后 `assets.chars` 里的键。
            var chars = assets != null && assets.TryGetValue("chars", out var rawChars) ? rawChars as Dictionary<string, object> : null;
            if (chars != null && chars.Count > 0)
            {
                foreach (var item in looked)
                {
                    string spine = null;
                    if (item.Rec.TryGetValue("assets", out var rawArt) && rawArt is Dictionary<string, object> art
                        && art.TryGetValue("spine", out var rawSpine) && rawSpine is string spineText) spine = spineText;
                    else if (item.Rec.TryGetValue("charId", out var rawCharId) && rawCharId is string charId) spine = charId;
                    if (spine != null && chars.ContainsKey(spine)) continue;
                    string reason = spine != null
                        ? item.Id + ": assets.spine \"" + spine + "\" is not in this install's model list (data/assets.json chars) — it renders as a flat portrait, not a model"
                        : item.Id + ": no assets.spine — it renders as a flat portrait, not a model. Reuse an installed spine id (an existing operator's) instead";
                    lines.Add($"[workshop] {item.Pack}: {reason}");
                    report.Looks.Add(Stronghold.Sim.KitShared.M("pack", item.Pack, "id", item.Id, "spine", spine,
                        "code", spine != null ? "MODEL_UNKNOWN" : "MODEL_MISSING", "reason", reason));
                }
            }

            // 怪物：`spine`（缺省是记录 id）跟着 `spineAliasOf` 走，最终必须落到一条带 `spine` 的条目。
            var enemies = assets != null && assets.TryGetValue("enemies", out var rawEnemies) ? rawEnemies as Dictionary<string, object> : null;
            if (enemies != null && enemies.Count > 0)
            {
                foreach (var item in lookedEnemies)
                {
                    string want = item.Rec.TryGetValue("spine", out var rawSpine) && rawSpine is string spineText && spineText.Length > 0
                        ? spineText : item.Id;
                    string cur = want;
                    bool ok = false;
                    for (int hop = 0; hop < 8 && !string.IsNullOrEmpty(cur); hop++)
                    {
                        if (!(enemies.TryGetValue(cur, out var rawEntry) && rawEntry is Dictionary<string, object> entry)) break;
                        if (entry.TryGetValue("spine", out var rawModel) && rawModel is Dictionary<string, object>) { ok = true; break; }
                        cur = entry.TryGetValue("spineAliasOf", out var rawAlias) && rawAlias is string alias && alias.Length > 0 ? alias : "";
                    }
                    if (ok) continue;
                    string enemyReason = enemies.ContainsKey(want)
                        ? item.Id + ": assets.enemies \"" + want + "\" carries no model of its own (no spine, and no spineAliasOf to borrow one) — it renders as a flat icon, not a model"
                        : item.Id + ": assets.spine \"" + want + "\" is not in this install's model list (data/assets.json enemies) — it renders as a flat icon, not a model";
                    lines.Add($"[workshop] {item.Pack}: {enemyReason}");
                    report.Looks.Add(Stronghold.Sim.KitShared.M("pack", item.Pack, "id", item.Id, "kind", "enemy", "spine", want,
                        "code", enemies.ContainsKey(want) ? "MODEL_MISSING" : "MODEL_UNKNOWN", "reason", enemyReason));
                }
            }

            // 特质授予的盟约（`trait.grantsBonds`）：读**合并后**的 chess 记录与 bonds 表。
            var chess = data.TryGetValue("chess", out var rawChess) ? rawChess as Dictionary<string, object> : null;
            var bonds = data.TryGetValue("bonds", out var rawBonds) ? rawBonds as Dictionary<string, object> : null;
            if (chess != null && bonds != null)
            {
                var bondIds = new HashSet<string>(bonds.Keys, StringComparer.Ordinal);
                foreach (var item in looked)
                {
                    var rec = chess.TryGetValue(item.Id, out var rawRec) ? rawRec as Dictionary<string, object> : null;
                    object trait = rec != null && rec.TryGetValue("trait", out var rawTrait) ? rawTrait : null;
                    foreach (var issueObj in Stronghold.Sim.Morph.TraitGrantIssues(trait, bondIds))
                    {
                        if (!(issueObj is Dictionary<string, object> issue)) continue;
                        string code = issue.TryGetValue("code", out var rawCode) ? rawCode as string : null;
                        string message = issue.TryGetValue("message", out var rawMessage) ? rawMessage as string : "";
                        string reason = item.Id + ": " + message;
                        lines.Add($"[workshop] {item.Pack}: {code}: {reason}");
                        report.TraitGrants.Add(Stronghold.Sim.KitShared.M("pack", item.Pack, "id", item.Id, "code", code,
                            "field", issue.TryGetValue("field", out var rawField) ? rawField : null,
                            "value", issue.TryGetValue("value", out var rawValue) ? rawValue : null,
                            "reason", reason));
                    }
                }
            }
            return report;
        }

        /// <summary>`ID_FIELD_BY_FILE`：记录里那个必须等于 key 的 id 字段。</summary>
        static string IdField(string file) => file switch
        {
            "chess" => "chessId",
            "units" => "charId",
            "items" => "id",
            "enemies" => "key",
            "stages" => "stageId",
            "waves" => "templateId",
            "tokens" => "tokenId",
            "bosses" => "bossId",
            "factions" => "factionId",
            "garrisons" => "garrisonId",
            "bands" => "bandId",
            "bonds" => "bondId",
            "effects" => "effectId",
            "choices" => "id",
            _ => null,
        };

        /// <summary>`reconBondMembers`：`recon_` 前缀的盟约记录，成员按合并后 `chess` 里携带该盟约的棋子重算。</summary>
        static void RecomputeReconBondMembers(Dictionary<string, object> data)
        {
            const string prefix = "recon_";
            if (!data.TryGetValue("bonds", out var rawBonds) || !(rawBonds is Dictionary<string, object> bonds)) return;
            if (!data.TryGetValue("chess", out var rawChess) || !(rawChess is Dictionary<string, object> chess)) return;

            foreach (var kv in bonds)
            {
                if (!kv.Key.StartsWith(prefix, StringComparison.Ordinal)) continue;
                if (!(kv.Value is Dictionary<string, object> rec)) continue;
                string baseId = kv.Key.Substring(prefix.Length);
                var members = new List<object>();
                var visible = new List<object>();
                var seen = new HashSet<string>(StringComparer.Ordinal);
                var seenVisible = new HashSet<string>(StringComparer.Ordinal);
                foreach (var chessKv in chess.Values)
                {
                    if (!(chessKv is Dictionary<string, object> piece)) continue;
                    if (piece.TryGetValue("isGolden", out var golden) && golden is bool g && g) continue;
                    if (!(piece.TryGetValue("chessId", out var rawId) && rawId is string chessId)) continue;
                    if (!(piece.TryGetValue("bonds", out var rawBondsList) && rawBondsList is List<object> bondIds)) continue;
                    if (!bondIds.Any(b => Equals(b, baseId))) continue;
                    // 名册写**正式 id**：包的棋子记录自己的 chessId 是 `recon_<正式 id>`，客户端只认正式 id。
                    string official = chessId.StartsWith(prefix, StringComparison.Ordinal) && chessId.Length > prefix.Length
                        ? chessId.Substring(prefix.Length) : chessId;
                    if (seen.Add(official)) members.Add(official);
                    bool hidden = piece.TryGetValue("visible", out var vis) && vis is bool v && !v;
                    if (!hidden && seenVisible.Add(official)) visible.Add(official);
                }
                var next = new Dictionary<string, object>(rec, StringComparer.Ordinal)
                {
                    ["members"] = members,
                    ["visibleMembers"] = visible,
                };
                bonds[kv.Key] = next;
            }
        }

        static object Get(Dictionary<string, object> dict, string key)
            => dict != null && dict.TryGetValue(key, out var value) ? value : null;

        /// <summary>`report.errors.push({ pack, file, id, code, reason[, definedBy] })`：一行点名，输的一方必须看到。</summary>
        static void ReportError(Dictionary<string, object> report, string pack, string file, string id, string code,
            string reason, string definedBy = null)
        {
            if (report == null || !(Get(report, "errors") is List<object> errors)) return;
            var entry = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["pack"] = pack,
                ["file"] = file,
                ["id"] = id,
                ["code"] = code,
                ["reason"] = reason,
            };
            if (definedBy != null) entry["definedBy"] = definedBy;
            errors.Add(entry);
        }

        /// <summary>
        /// `linkWorkshopStages`（+ `ensureReconModes`）：包**新增**的地图追加到它自己声明的 `modes[*].stages`；
        /// 重构模式的战场池只认本包声明的地图（一个难度一张都没声明时保留继承来的池）。
        /// </summary>
        static bool LinkWorkshopStages(Dictionary<string, object> data, Dictionary<string, List<string>> addedByFile)
        {
            if (!addedByFile.TryGetValue("stages", out var added) || added.Count == 0) return false;
            if (!(Get(data, "stages") is Dictionary<string, object> stages)) return false;
            if (!(Get(data, "config") is Dictionary<string, object> config)) return false;
            if (!(Get(config, "modes") is Dictionary<string, object> modes)) return false;

            var modeCopy = new Dictionary<string, object>(modes, StringComparer.Ordinal);
            Stronghold.Sim.ReconModes.EnsureReconModes(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["modes"] = modeCopy,
            });
            bool touched = false;
            foreach (var id in added)
            {
                if (!(stages.TryGetValue(id, out var rawStage) && rawStage is Dictionary<string, object> stage)) continue;
                if (!(Get(stage, "modes") is List<object> declared)) continue;
                foreach (var rawMode in declared)
                {
                    if (!(rawMode is string modeId)) continue;
                    if (!(modeCopy.TryGetValue(modeId, out var rawModeRec) && rawModeRec is Dictionary<string, object> mode)) continue;
                    var list = Get(mode, "stages") is List<object> existing ? new List<object>(existing) : new List<object>();
                    if (list.Any(x => Equals(x, id))) continue;
                    list.Add(id);
                    modeCopy[modeId] = new Dictionary<string, object>(mode, StringComparer.Ordinal) { ["stages"] = list };
                    touched = true;
                }
            }
            foreach (var modeId in modeCopy.Keys.Where(k => k.StartsWith("mode_recon_", StringComparison.Ordinal)).ToList())
            {
                var declaredHere = added.Where(id => stages.TryGetValue(id, out var rawStage)
                    && rawStage is Dictionary<string, object> stage
                    && Get(stage, "modes") is List<object> declared
                    && declared.Any(x => Equals(x, modeId))).ToList();
                if (declaredHere.Count == 0) continue;
                if (!(modeCopy[modeId] is Dictionary<string, object> mode)) continue;
                var current = Get(mode, "stages") as List<object>;
                if (current != null && current.Count == declaredHere.Count
                    && current.Select(x => x as string).SequenceEqual(declaredHere)) continue;
                modeCopy[modeId] = new Dictionary<string, object>(mode, StringComparer.Ordinal)
                {
                    ["stages"] = declaredHere.Cast<object>().ToList(),
                };
                touched = true;
            }
            if (!touched) return false;
            data["config"] = new Dictionary<string, object>(config, StringComparer.Ordinal) { ["modes"] = modeCopy };
            return true;
        }

        /// <summary>`mergeWorkshopSupport`：把包声明的助战干员推进 `data.support.pool[tier]`（`workshop:false` 时整条关掉）。</summary>
        static bool MergeSupport(Dictionary<string, object> data, List<Pack> packs, Dictionary<string, object> report = null)
        {
            var packsList = packs.Select(p => (object)p.ToDict()).ToList();
            var resolved = Stronghold.Sim.WorkshopSupport.WorkshopSupportEntries(data, packsList);
            if (report != null && resolved.TryGetValue("errors", out var rawErrors) && rawErrors is List<object> errors)
                foreach (var item in errors) ((List<object>)report["errors"]).Add(item);
            if (!(Get(resolved, "entries") is List<object> entries) || entries.Count == 0) return false;
            if (!(Get(data, "support") is Dictionary<string, object> support))
            {
                if (report != null)
                {
                    var seen = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var item in entries)
                    {
                        var entry = item as Dictionary<string, object>;
                        string packId = entry != null ? Get(entry, "pack") as string : null;
                        if (packId == null || !seen.Add(packId)) continue;
                        ((List<object>)report["errors"]).Add(Stronghold.Sim.KitShared.M("pack", packId, "file", "support",
                            "id", entry != null ? Get(entry, "id") : null,
                            "code", "MANIFEST_MISSING",
                            "reason", "this pack declares 助战 operators, but data/support.json is missing — 助战 is off for this install"));
                    }
                }
                return false;
            }
            // `"workshop": false`：安装方关掉了整条通道 —— 只报一句，不动数据（JS 的 `report.supportOff`）。
            if (Get(support, "workshop") is bool off && !off)
            {
                if (report != null) report["supportOff"] = true;
                return false;
            }

            var pool = new Dictionary<string, object>(
                Get(support, "pool") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal),
                StringComparer.Ordinal);
            var addedPerPack = new Dictionary<string, List<object>>(StringComparer.Ordinal);
            foreach (var item in entries)
            {
                if (!(item is Dictionary<string, object> entry)) continue;
                string id = Get(entry, "id") as string;
                string key = Get(entry, "tier") is double tier
                    ? ((int)tier).ToString(System.Globalization.CultureInfo.InvariantCulture)
                    : Convert.ToString(Get(entry, "tier"), System.Globalization.CultureInfo.InvariantCulture);
                var list = Get(pool, key) is List<object> existing ? new List<object>(existing) : new List<object>();
                if (!list.Any(x => Equals(x, id))) list.Add(id);
                list.Sort((a, b) => string.CompareOrdinal(a as string ?? "", b as string ?? ""));
                pool[key] = list;
                string owner = Get(entry, "pack") as string;
                if (owner != null && id != null)
                {
                    if (!addedPerPack.TryGetValue(owner, out var ids)) addedPerPack[owner] = ids = new List<object>();
                    ids.Add(id);
                }
            }
            data["support"] = new Dictionary<string, object>(support, StringComparer.Ordinal) { ["pool"] = pool };
            if (report != null)
            {
                var byPack = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in addedPerPack) byPack[kv.Key] = kv.Value;
                report["support"] = byPack;
            }
            return true;
        }

        /// <summary>`mergeWorkshopOperators`：包声明的新干员进 `backups.diy.ownedPool` 与 `diy.operators`。</summary>
        static bool MergeOperators(Dictionary<string, object> data, List<Pack> packs, Dictionary<string, object> report = null)
        {
            var packsList = packs.Select(p => (object)p.ToDict()).ToList();
            var resolved = Stronghold.Sim.WorkshopOperators.WorkshopOperatorEntries(data, packsList);
            if (report != null && resolved.TryGetValue("errors", out var rawErrors) && rawErrors is List<object> errors)
                foreach (var item in errors) ((List<object>)report["errors"]).Add(item);
            if (!(Get(resolved, "entries") is List<object> entries) || entries.Count == 0) return false;
            if (!(Get(data, "backups") is Dictionary<string, object> backups)) return false;
            if (!(Get(backups, "diy") is Dictionary<string, object> diy)) return false;

            var pool = new List<object>(Get(diy, "ownedPool") as List<object> ?? new List<object>());
            var operators = new Dictionary<string, object>(
                Get(diy, "operators") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal),
                StringComparer.Ordinal);
            var addedPerPack = new Dictionary<string, List<object>>(StringComparer.Ordinal);
            foreach (var item in entries)
            {
                if (!(item is Dictionary<string, object> entry)) continue;
                string id = Get(entry, "id") as string;
                if (id == null) continue;
                if (!pool.Any(x => Equals(x, id))) pool.Add(id);
                operators[id] = Get(entry, "rec");
                string owner = Get(entry, "pack") as string;
                if (owner != null)
                {
                    if (!addedPerPack.TryGetValue(owner, out var ids)) addedPerPack[owner] = ids = new List<object>();
                    ids.Add(id);
                }
            }
            var nextDiy = new Dictionary<string, object>(diy, StringComparer.Ordinal)
            {
                ["ownedPool"] = pool,
                ["operators"] = operators,
            };
            data["backups"] = new Dictionary<string, object>(backups, StringComparer.Ordinal) { ["diy"] = nextDiy };
            if (report != null)
            {
                var byPack = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in addedPerPack) byPack[kv.Key] = kv.Value;
                report["operators"] = byPack;
            }
            return true;
        }

        /// <summary>
        /// `stripPackOperators` 的**包声明**通道（`apply:false` 时唯一会改数据的那条）：包把某个已在自选池里的干员
        /// 做成了棋子，且它声明了 `stripDiyOverlaps: true` 或 `behaviour: diyPoolOverlap=strip` ⇒ 从 `ownedPool` 摘掉。
        /// </summary>
        static bool StripDeclaredOperators(Dictionary<string, object> data, List<Pack> packs,
            Dictionary<string, object> report = null)
        {
            if (!(Get(data, "backups") is Dictionary<string, object> backups)) return false;
            if (!(Get(backups, "diy") is Dictionary<string, object> diy)) return false;
            if (!(Get(diy, "ownedPool") is List<object> ownedPool)) return false;

            var inPool = new HashSet<string>(ownedPool.OfType<string>(), StringComparer.Ordinal);
            var declaredStripped = new List<string>();
            foreach (var pack in packs)
            {
                bool strips = pack.StripDiyOverlaps || BehaviourValue(pack.Behaviour, "diyPoolOverlap") == "strip";
                if (!strips) continue;
                if (!pack.Files.TryGetValue("chess", out var chess)) continue;
                var charIds = new SortedSet<string>(StringComparer.Ordinal);
                foreach (var kv in chess)
                {
                    if (kv.Value is Dictionary<string, object> rec
                        && Get(rec, "charId") is string charId && charId.Length > 0)
                        charIds.Add(charId);
                }
                foreach (var charId in charIds)
                    if (inPool.Contains(charId)) declaredStripped.Add(charId);
            }
            var drop = new HashSet<string>(declaredStripped, StringComparer.Ordinal);
            // 被摘掉的干员不再躺在池里，所以它也不该继续出现在「本包往池里加过谁」那份报告里（JS 的同一段收尾）。
            if (drop.Count > 0 && report != null && Get(report, "operators") is Dictionary<string, object> operatorReport)
            {
                foreach (var key in operatorReport.Keys.ToList())
                {
                    if (!(operatorReport[key] is List<object> ids)) continue;
                    var kept = ids.Where(x => !(x is string id && drop.Contains(id))).ToList();
                    if (kept.Count > 0) operatorReport[key] = kept; else operatorReport.Remove(key);
                }
            }
            if (drop.Count == 0) return false;
            var remaining = ownedPool.Where(x => !(x is string id && drop.Contains(id))).ToList();
            if (remaining.Count == ownedPool.Count) return false;
            data["backups"] = new Dictionary<string, object>(backups, StringComparer.Ordinal)
            {
                ["diy"] = new Dictionary<string, object>(diy, StringComparer.Ordinal) { ["ownedPool"] = remaining },
            };
            return true;
        }

        /// <summary>`behaviourValue(decl, switch)`：只在包自己声明了这条开关时读它（缺省档按表）。</summary>
        static string BehaviourValue(List<object> behaviour, string name)
        {
            string fallback = name == "diyPoolOverlap" ? "report" : null;
            if (behaviour == null) return fallback;
            foreach (var item in behaviour)
            {
                if (!(item is Dictionary<string, object> entry)) continue;
                if (Get(entry, "switch") as string != name) continue;
                return Get(entry, "option") as string ?? fallback;
            }
            return fallback;
        }

        // ---- 素材表（`mergeWorkshopVoices` / BondIcons / ItemIcons / Fx）-----------------------------------

        const string MediaPrefix = "/workshop-assets/";

        /// <summary>工坊素材 URL：`&lt;prefix&gt;&lt;包 id&gt;/&lt;逐段百分号编码的包内路径&gt;`。</summary>
        static string MediaUrl(string packId, string rel)
            => MediaPrefix + packId + "/" + string.Join("/", rel.Split('/').Select(Uri.EscapeDataString));

        /// <summary>`workshopVoiceIndex`：`{ charId: { slot: [url] } }`；`lang` 为 null 读默认配音表 `voices`。</summary>
        static Dictionary<string, Dictionary<string, List<string>>> VoiceIndex(List<Pack> packs, string lang)
        {
            var output = new Dictionary<string, Dictionary<string, List<string>>>(StringComparer.Ordinal);
            foreach (var pack in packs)
            {
                Dictionary<string, object> table = pack.Voices;
                if (lang != null)
                    table = pack.VoiceLangs != null && pack.VoiceLangs.TryGetValue(lang, out var raw) ? raw as Dictionary<string, object> : null;
                if (table == null) continue;
                foreach (var charKv in table)
                {
                    if (!(charKv.Value is Dictionary<string, object> slots)) continue;
                    foreach (var slotKv in slots)
                    {
                        if (!(slotKv.Value is List<object> files) || files.Count == 0) continue;
                        if (!output.TryGetValue(charKv.Key, out var bySlot))
                            output[charKv.Key] = bySlot = new Dictionary<string, List<string>>(StringComparer.Ordinal);
                        if (!bySlot.TryGetValue(slotKv.Key, out var urls))
                            bySlot[slotKv.Key] = urls = new List<string>();
                        foreach (var file in files)
                        {
                            if (!(file is string rel) || rel.Length == 0) continue;
                            urls.Add(MediaUrl(pack.Id, rel));
                        }
                    }
                }
            }
            return output;
        }

        /// <summary>`appendVoiceLines`：官方那一份（字符串或数组）先归一成数组，再追加包的行（去重保序）。</summary>
        static Dictionary<string, object> AppendVoiceLines(Dictionary<string, object> table,
            Dictionary<string, Dictionary<string, List<string>>> index)
        {
            var output = new Dictionary<string, object>(table, StringComparer.Ordinal);
            foreach (var charKv in index)
            {
                var lines = output.TryGetValue(charKv.Key, out var rawLines) && rawLines is Dictionary<string, object> existing
                    ? new Dictionary<string, object>(existing, StringComparer.Ordinal)
                    : new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var slotKv in charKv.Value)
                {
                    var merged = new List<object>();
                    if (lines.TryGetValue(slotKv.Key, out var current))
                    {
                        if (current is List<object> list) merged.AddRange(list);
                        else if (current is string single && single.Length > 0) merged.Add(single);
                    }
                    foreach (var url in slotKv.Value)
                        if (!merged.Any(x => Equals(x, url))) merged.Add(url);
                    lines[slotKv.Key] = merged;
                }
                output[charKv.Key] = lines;
            }
            return output;
        }

        /// <summary>`mergeWorkshopVoices`：默认配音进 `assets.audio.voice`，其它配音进 `assets.audio.voiceLangs[lang]`。</summary>
        static bool MergeVoices(Dictionary<string, object> data, List<Pack> packs, Dictionary<string, object> report = null)
        {
            var index = VoiceIndex(packs, null);
            var langs = packs.SelectMany(p => p.VoiceLangs?.Keys ?? Enumerable.Empty<string>())
                .Distinct(StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal).ToList();
            if (index.Count == 0 && langs.Count == 0) return false;
            if (!(Get(data, "assets") is Dictionary<string, object> assets))
            {
                foreach (var pack in packs)
                    if ((pack.Voices != null && pack.Voices.Count > 0) || (pack.VoiceLangs != null && pack.VoiceLangs.Count > 0))
                        ReportError(report, pack.Id, "assets", "audio.voice", "MANIFEST_MISSING",
                            "this pack declares voice lines, but data/assets.json is missing — run `npm run assets` so the client has an audio manifest to extend");
                return false;
            }

            var audio = Get(assets, "audio") is Dictionary<string, object> existingAudio
                ? new Dictionary<string, object>(existingAudio, StringComparer.Ordinal)
                : new Dictionary<string, object>(StringComparer.Ordinal);
            audio["voice"] = AppendVoiceLines(
                Get(audio, "voice") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal), index);
            if (langs.Count > 0)
            {
                var baseLangs = Get(audio, "voiceLangs") is Dictionary<string, object> existingLangs
                    ? new Dictionary<string, object>(existingLangs, StringComparer.Ordinal)
                    : new Dictionary<string, object>(StringComparer.Ordinal);
                var voiceLangs = new Dictionary<string, object>(baseLangs, StringComparer.Ordinal);
                foreach (var lang in langs)
                {
                    var baseTable = Get(baseLangs, lang) as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
                    voiceLangs[lang] = AppendVoiceLines(baseTable, VoiceIndex(packs, lang));
                }
                audio["voiceLangs"] = voiceLangs;
            }
            data["assets"] = new Dictionary<string, object>(assets, StringComparer.Ordinal) { ["audio"] = audio };
            if (report != null)
            {
                // `report.voices` / `report.voiceLangs`：按包 id 排序后数每个包**声明**的台词行数（启动日志那一段）。
                var sorted = packs.OrderBy(p => p.Id, StringComparer.Ordinal).ToList();
                var counts = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var pack in sorted)
                {
                    int n = CountVoiceLines(pack.Voices);
                    if (n > 0) counts[pack.Id] = (double)n;
                }
                if (counts.Count > 0) report["voices"] = counts;
                if (langs.Count > 0)
                {
                    var langCounts = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var lang in langs)
                    {
                        foreach (var pack in sorted)
                        {
                            var table = pack.VoiceLangs != null && pack.VoiceLangs.TryGetValue(lang, out var rawTable)
                                ? rawTable as Dictionary<string, object> : null;
                            int n = CountVoiceLines(table);
                            if (n == 0) continue;
                            if (!langCounts.TryGetValue(pack.Id, out var entry) || !(entry is Dictionary<string, object> byLang))
                                langCounts[pack.Id] = byLang = new Dictionary<string, object>(StringComparer.Ordinal);
                            byLang[lang] = (double)n;
                        }
                    }
                    if (langCounts.Count > 0) report["voiceLangs"] = langCounts;
                }
            }
            return true;
        }

        /// <summary>`countVoiceLines`：一张 `<charId> → <slot> → [路径]>` 表声明了多少行。</summary>
        static int CountVoiceLines(Dictionary<string, object> table)
        {
            int n = 0;
            if (table == null) return 0;
            foreach (var slotsKv in table)
            {
                if (!(slotsKv.Value is Dictionary<string, object> slots)) continue;
                foreach (var filesKv in slots)
                    if (filesKv.Value is List<object> files) n += files.Count;
            }
            return n;
        }

        /// <summary>`workshopBondIconIndex` / `workshopItemIconIndex`：按包 id 排序、先到先得，逐段编码。</summary>
        static Dictionary<string, string> IconIndex(List<Pack> packs, Func<Pack, Dictionary<string, object>> pick)
        {
            var output = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var pack in packs)
            {
                var icons = pick(pack);
                if (icons == null) continue;
                foreach (var kv in icons)
                {
                    if (output.ContainsKey(kv.Key)) continue;
                    if (kv.Value is string rel && rel.Length > 0) output[kv.Key] = MediaUrl(pack.Id, rel);
                }
            }
            return output;
        }

        /// <summary>`mergeWorkshopBondIcons`：并进 `assets.bonds`（官方已有的 id 被替换，新的追加）。</summary>
        static bool MergeBondIcons(Dictionary<string, object> data, List<Pack> packs,
            Action<string, string, string, string, string, string> addError = null, Dictionary<string, object> report = null)
        {
            var index = IconIndex(packs, p => p.BondIcons);
            if (index.Count == 0) return false;
            // 谁跟谁抢了同一个 id：按包 id 排序后第一个赢，后者点名（不阻断，但作者必须知道）。
            var claimed = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var pack in packs)
            {
                if (pack.BondIcons == null) continue;
                foreach (var kv in pack.BondIcons)
                {
                    if (claimed.TryGetValue(kv.Key, out var holder))
                        addError?.Invoke(pack.Id, "assets", "bonds." + kv.Key, "ASSET_COLLISION", holder,
                            "another pack (" + holder + ") already ships an icon for this bond; keep only one");
                    else claimed[kv.Key] = pack.Id;
                }
            }
            if (!(Get(data, "assets") is Dictionary<string, object> assets))
            {
                foreach (var pack in packs)
                    if (pack.BondIcons != null && pack.BondIcons.Count > 0)
                        ReportError(report, pack.Id, "assets", "bonds", "MANIFEST_MISSING",
                            "this pack ships a bond icon, but data/assets.json is missing — run `npm run assets` so the client has a manifest to extend");
                return false;
            }
            var bonds = Get(assets, "bonds") is Dictionary<string, object> existing
                ? new Dictionary<string, object>(existing, StringComparer.Ordinal)
                : new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in index) bonds[kv.Key] = kv.Value;
            data["assets"] = new Dictionary<string, object>(assets, StringComparer.Ordinal) { ["bonds"] = bonds };
            if (report != null)
            {
                var counts = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in claimed)
                {
                    if (!counts.TryGetValue(kv.Value, out var list)) counts[kv.Value] = list = new List<object>();
                    ((List<object>)list).Add(kv.Key);
                }
                foreach (var list in counts.Values) ((List<object>)list).Sort((a, b) => string.CompareOrdinal(a as string, b as string));
                if (counts.Count > 0) report["bondIcons"] = counts;
            }
            return true;
        }

        /// <summary>`mergeWorkshopItemIcons`：并进 `assets.items`（官方没有这张表时整条跳过 —— 不凭空造）。</summary>
        static bool MergeItemIcons(Dictionary<string, object> data, List<Pack> packs,
            Action<string, string, string, string, string, string> addError = null, Dictionary<string, object> report = null)
        {
            var index = IconIndex(packs, p => p.ItemIcons);
            if (index.Count == 0) return false;
            var claimed = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var pack in packs)
            {
                if (pack.ItemIcons == null) continue;
                foreach (var kv in pack.ItemIcons)
                {
                    if (claimed.TryGetValue(kv.Key, out var holder))
                        addError?.Invoke(pack.Id, "assets", "items." + kv.Key, "ASSET_COLLISION", holder,
                            "another pack (" + holder + ") already ships an icon for this item; keep only one");
                    else claimed[kv.Key] = pack.Id;
                }
            }
            if (!(Get(data, "assets") is Dictionary<string, object> assets) || !(Get(assets, "items") is Dictionary<string, object> existing)) 
            {
                foreach (var pack in packs)
                    if (pack.ItemIcons != null && pack.ItemIcons.Count > 0)
                        ReportError(report, pack.Id, "assets", "items", "MANIFEST_MISSING",
                            "this pack ships an item icon, but data/assets.json has no \"items\" map — run `npm run assets` so the client has an icon table to extend");
                return false;
            }
            var items = new Dictionary<string, object>(existing, StringComparer.Ordinal);
            foreach (var kv in index) items[kv.Key] = kv.Value;
            data["assets"] = new Dictionary<string, object>(assets, StringComparer.Ordinal) { ["items"] = items };
            if (report != null)
            {
                var counts = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in claimed)
                {
                    if (!counts.TryGetValue(kv.Value, out var list)) counts[kv.Value] = list = new List<object>();
                    ((List<object>)list).Add(kv.Key);
                }
                foreach (var list in counts.Values) ((List<object>)list).Sort((a, b) => string.CompareOrdinal(a as string, b as string));
                if (counts.Count > 0) report["itemIcons"] = counts;
            }
            return true;
        }

        // ---- 外观素材（`workshopArtIndex` / `mergeWorkshopArt` / `mergeWorkshopFlatArt`）-----------------

        sealed class ArtShape
        {
            public string[] Urls = Array.Empty<string>();
            public string[] Strings = Array.Empty<string>();
            public string[] Maps = Array.Empty<string>();
            public string[] Objects = Array.Empty<string>();
            /// <summary>`'sides'`（spine 在 front/back 两层下）/ `'flat'`（条目上直接是 spine）/ null。</summary>
            public string Spine;
            public bool Flat;
            /// <summary>扁平表的落点路径；非扁平表缺省就是表名本身。</summary>
            public string[] Target;
        }

        /// <summary>`ART_TABLES`：形状与 `data/assets.json` 里对应条目 1:1（字段只描述「哪些是路径、spine 在哪一层」）。</summary>
        static readonly Dictionary<string, ArtShape> ArtTables = new Dictionary<string, ArtShape>(StringComparer.Ordinal)
        {
            ["chars"] = new ArtShape
            {
                Urls = new[] { "avatar", "avatarE2", "portrait", "portraitE2" },
                Spine = "sides",
            },
            ["enemies"] = new ArtShape
            {
                Urls = new[] { "icon" },
                Strings = new[] { "spineAliasOf" },
                Spine = "flat",
            },
            ["tokens"] = new ArtShape
            {
                Urls = new[] { "avatar", "portrait" },
                Strings = new[] { "owner", "spineVariant" },
                Spine = "flat",
            },
            ["skills"] = new ArtShape { Flat = true, Target = new[] { "skills" } },
            ["profSub"] = new ArtShape { Flat = true, Target = new[] { "prof", "sub" } },
            ["bonds"] = new ArtShape { Flat = true, Target = new[] { "bonds" } },
            ["bands"] = new ArtShape { Flat = true, Target = new[] { "bands" } },
            ["sfxUnits"] = new ArtShape
            {
                Target = new[] { "audio", "sfx", "units" },
                Urls = new[] { "attack", "hit", "skill", "die", "born" },
                Maps = new[] { "skills", "attacks", "hits" },
                Objects = new[] { "mix", "attackMix", "hitMix" },
            },
        };

        /// <summary>`workshopArtIndex`：`{ 表: { id: 条目 } }`（扁平表的值是 URL 字符串），按包 id 排序、先到先得。</summary>
        static Dictionary<string, Dictionary<string, object>> ArtIndex(List<Pack> packs)
        {
            var output = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            foreach (var pack in packs)
            {
                if (pack.Art == null) continue;
                foreach (var tableKv in pack.Art)
                {
                    if (!ArtTables.TryGetValue(tableKv.Key, out var shape)) continue;
                    if (!(tableKv.Value is Dictionary<string, object> entries)) continue;
                    if (!output.TryGetValue(tableKv.Key, out var bucket))
                        output[tableKv.Key] = bucket = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var entryKv in entries)
                    {
                        if (bucket.ContainsKey(entryKv.Key)) continue;
                        if (shape.Flat)
                        {
                            if (entryKv.Value is string rel && rel.Length > 0) bucket[entryKv.Key] = MediaUrl(pack.Id, rel);
                            continue;
                        }
                        if (entryKv.Value is Dictionary<string, object> entry)
                            bucket[entryKv.Key] = ArtEntryUrls(entry, shape, pack.Id);
                    }
                }
            }
            return output;
        }

        /// <summary>`artEntryUrls`：路径字段换 URL、`maps` 逐项换、`objects` 原样抄、`spine` 再往下一层。</summary>
        static Dictionary<string, object> ArtEntryUrls(Dictionary<string, object> entry, ArtShape shape, string packId)
        {
            var output = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in entry)
            {
                if (shape.Urls.Contains(kv.Key)) output[kv.Key] = MediaUrl(packId, kv.Value as string ?? "");
                else if (shape.Strings.Contains(kv.Key)) output[kv.Key] = kv.Value;
                else if (shape.Maps.Contains(kv.Key) && kv.Value is Dictionary<string, object> byIndex)
                {
                    var mapped = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var indexKv in byIndex) mapped[indexKv.Key] = MediaUrl(packId, indexKv.Value as string ?? "");
                    output[kv.Key] = mapped;
                }
                else if (shape.Objects.Contains(kv.Key)) output[kv.Key] = kv.Value;
                else if (kv.Key == "spine" && kv.Value is Dictionary<string, object> spine)
                {
                    if (shape.Spine == "flat") output["spine"] = SpineUrls(spine, packId);
                    else
                    {
                        var sides = new Dictionary<string, object>(StringComparer.Ordinal);
                        foreach (var sideKv in spine)
                            sides[sideKv.Key] = sideKv.Value is Dictionary<string, object> side ? SpineUrls(side, packId) : sideKv.Value;
                        output["spine"] = sides;
                    }
                }
            }
            return output;
        }

        /// <summary>`spineUrls`：`skel` / `atlas` 换 URL、`textures` 逐条换，其余原样抄。</summary>
        static Dictionary<string, object> SpineUrls(Dictionary<string, object> spine, string packId)
        {
            var output = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in spine)
            {
                if (kv.Key == "skel" || kv.Key == "atlas") output[kv.Key] = MediaUrl(packId, kv.Value as string ?? "");
                else if (kv.Key == "textures" && kv.Value is List<object> textures)
                    output[kv.Key] = textures.Select(t => (object)MediaUrl(packId, t as string ?? "")).ToList();
                else output[kv.Key] = kv.Value;
            }
            return output;
        }

        /// <summary>`mergeArtEntry`：字段级合并；`spine` 再往里一层；`maps` 按 index 逐项合并。</summary>
        static Dictionary<string, object> MergeArtEntry(Dictionary<string, object> current, Dictionary<string, object> patch, ArtShape shape)
        {
            var output = new Dictionary<string, object>(current, StringComparer.Ordinal);
            foreach (var kv in patch)
            {
                if (kv.Key != "spine" || !(kv.Value is Dictionary<string, object> patchSpine))
                {
                    bool byIndex = shape != null && shape.Maps.Contains(kv.Key);
                    if (byIndex && kv.Value is Dictionary<string, object> patchMap
                        && current.TryGetValue(kv.Key, out var rawMap) && rawMap is Dictionary<string, object> currentMap)
                    {
                        var mergedMap = new Dictionary<string, object>(currentMap, StringComparer.Ordinal);
                        foreach (var indexKv in patchMap) mergedMap[indexKv.Key] = indexKv.Value;
                        output[kv.Key] = mergedMap;
                    }
                    else output[kv.Key] = kv.Value;
                    continue;
                }
                var spine = current.TryGetValue("spine", out var rawSpine) && rawSpine is Dictionary<string, object> currentSpine
                    ? new Dictionary<string, object>(currentSpine, StringComparer.Ordinal)
                    : new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var sideKv in patchSpine)
                {
                    if (sideKv.Value is Dictionary<string, object> patchSide
                        && spine.TryGetValue(sideKv.Key, out var rawSide) && rawSide is Dictionary<string, object> currentSide)
                    {
                        var mergedSide = new Dictionary<string, object>(currentSide, StringComparer.Ordinal);
                        foreach (var fieldKv in patchSide) mergedSide[fieldKv.Key] = fieldKv.Value;
                        spine[sideKv.Key] = mergedSide;
                    }
                    else spine[sideKv.Key] = sideKv.Value;
                }
                output["spine"] = spine;
            }
            return output;
        }

        /// <summary>沿 `target` 逐段浅复制出一串容器（写完自底向上拼回去）。</summary>
        static Dictionary<string, object> Descend(Dictionary<string, object> root, string[] target,
            List<(Dictionary<string, object> Owner, string Key, Dictionary<string, object> Value)> chain)
        {
            var current = root;
            foreach (var segment in target)
            {
                var inner = current.TryGetValue(segment, out var raw) && raw is Dictionary<string, object> dict
                    ? new Dictionary<string, object>(dict, StringComparer.Ordinal)
                    : new Dictionary<string, object>(StringComparer.Ordinal);
                chain.Add((current, segment, inner));
                current = inner;
            }
            return current;
        }

        static void Commit(List<(Dictionary<string, object> Owner, string Key, Dictionary<string, object> Value)> chain)
        {
            for (int i = chain.Count - 1; i >= 0; i--) chain[i].Owner[chain[i].Key] = chain[i].Value;
        }

        /// <summary>
        /// `artClaims`：按包 id 排序后同一个 `&lt;表&gt;.&lt;id&gt;` 第一个赢，后面的点名 `ASSET_COLLISION`
        /// （只写日志、不改数据）。返回 `"&lt;表&gt;.&lt;id&gt;" → 赢家包 id`，供启动日志摘要按包归拢。
        /// </summary>
        static Dictionary<string, string> ReportArtClaims(List<Pack> packs, bool flat,
            Action<string, string, string, string, string, string> addError)
        {
            var claimed = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var pack in packs)
            {
                if (pack.Art == null) continue;
                foreach (var tableKv in pack.Art)
                {
                    if (!ArtTables.TryGetValue(tableKv.Key, out var shape) || shape.Flat != flat) continue;
                    if (!(tableKv.Value is Dictionary<string, object> entries)) continue;
                    foreach (var entryKv in entries)
                    {
                        string key = tableKv.Key + "." + entryKv.Key;
                        if (claimed.TryGetValue(key, out var holder))
                            addError?.Invoke(pack.Id, "assets", key, "ASSET_COLLISION", holder,
                                "another pack (" + holder + ") already ships art for this entry; keep only one");
                        else claimed[key] = pack.Id;
                    }
                }
            }
            return claimed;
        }

        /// <summary>`artClaimCounts`：claim 表按包归拢（每包内按 key 排序）。</summary>
        static Dictionary<string, object> ClaimCounts(Dictionary<string, string> claimed, Func<string, bool> include = null)
        {
            var counts = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in claimed)
            {
                string table = kv.Key.Substring(0, kv.Key.IndexOf('.'));
                if (include != null && !include(table)) continue;
                if (!counts.TryGetValue(kv.Value, out var list)) counts[kv.Value] = list = new List<object>();
                ((List<object>)list).Add(kv.Key);
            }
            foreach (var list in counts.Values) ((List<object>)list).Sort((a, b) => string.CompareOrdinal(a as string, b as string));
            return counts;
        }

        /// <summary>`mergeWorkshopArt`：`chars` / `enemies` / `tokens` / `sfxUnits` 字段级并进各自的落点。</summary>
        static bool MergeArt(Dictionary<string, object> data, List<Pack> packs,
            Action<string, string, string, string, string, string> addError = null, Dictionary<string, object> report = null)
        {
            var index = ArtIndex(packs);
            var tables = index.Keys.Where(t => !ArtTables[t].Flat).ToList();
            if (tables.Count == 0) return false;
            var claims = ReportArtClaims(packs, false, addError);
            if (!(Get(data, "assets") is Dictionary<string, object> assets))
            {
                foreach (var pack in packs)
                {
                    if (pack.Art == null) continue;
                    bool anyObject = pack.Art.Keys.Any(t => ArtTables.TryGetValue(t, out var shape) && !shape.Flat);
                    if (anyObject)
                        ReportError(report, pack.Id, "assets", "art", "MANIFEST_MISSING",
                            "this pack ships art (avatars / portraits / spine models), but data/assets.json is missing — run `npm run assets` so the client has a manifest to extend");
                }
                return false;
            }
            if (report != null) report["art"] = ClaimCounts(claims);

            var next = new Dictionary<string, object>(assets, StringComparer.Ordinal);
            foreach (var table in tables)
            {
                var shape = ArtTables[table];
                string[] target = shape.Target != null && shape.Target.Length > 0 ? shape.Target : new[] { table };
                var chain = new List<(Dictionary<string, object>, string, Dictionary<string, object>)>();
                var container = Descend(next, target, chain);
                foreach (var kv in index[table])
                {
                    var current = container.TryGetValue(kv.Key, out var raw) && raw is Dictionary<string, object> rec
                        ? rec : new Dictionary<string, object>(StringComparer.Ordinal);
                    container[kv.Key] = MergeArtEntry(current, (Dictionary<string, object>)kv.Value, shape);
                }
                Commit(chain);
            }
            data["assets"] = next;
            return true;
        }

        /// <summary>
        /// `mergeWorkshopFlatArt`：`skills` / `profSub` / `bonds` / `bands` 的条目本身就是路径。
        /// 落点是 `assets.&lt;表&gt;` 自己的那两张（`bonds` / `bands`）**必须本来就有这张表**，否则跳过（不凭空造）。
        /// </summary>
        static bool MergeFlatArt(Dictionary<string, object> data, List<Pack> packs,
            Action<string, string, string, string, string, string> addError = null, Dictionary<string, object> report = null)
        {
            var index = ArtIndex(packs);
            var tables = index.Keys.Where(t => ArtTables[t].Flat).ToList();
            if (tables.Count == 0) return false;
            var claims = ReportArtClaims(packs, true, addError);
            if (!(Get(data, "assets") is Dictionary<string, object> assets))
            {
                foreach (var pack in packs)
                {
                    if (pack.Art == null) continue;
                    bool anyFlat = pack.Art.Keys.Any(t => ArtTables.TryGetValue(t, out var shape) && shape.Flat);
                    if (anyFlat)
                        ReportError(report, pack.Id, "assets", "art", "MANIFEST_MISSING",
                            "this pack ships skill / sub-profession icons, but data/assets.json is missing — run `npm run assets` so the client has an icon table to extend");
                }
                return false;
            }

            var next = new Dictionary<string, object>(assets, StringComparer.Ordinal);
            var mergedTables = new HashSet<string>(StringComparer.Ordinal);
            foreach (var table in tables)
            {
                var target = ArtTables[table].Target;
                bool ownMap = target.Length == 1 && target[0] == table;
                if (ownMap && !(Get(next, target[0]) is Dictionary<string, object>))
                {
                    foreach (var pack in packs)
                    {
                        if (pack.Art == null || !pack.Art.ContainsKey(table)) continue;
                        ReportError(report, pack.Id, "assets", "art." + table, "MANIFEST_MISSING",
                            "this pack ships art." + table + " icons, but data/assets.json has no \"" + target[0]
                            + "\" map — run `npm run assets` so the client has a table to extend");
                    }
                    continue;
                }
                var chain = new List<(Dictionary<string, object>, string, Dictionary<string, object>)>();
                var container = Descend(next, target, chain);
                foreach (var kv in index[table]) container[kv.Key] = kv.Value;
                Commit(chain);
                mergedTables.Add(table);
            }
            data["assets"] = next;
            // `flatArt` 只数**真的并进去了**的表（缺落点的那几张不算：日志里数了却没并，就是一句假话）。
            if (report != null) report["flatArt"] = ClaimCounts(claims, mergedTables.Contains);
            return true;
        }

        /// <summary>
        /// `mergeWorkshopSkins`：时装并进 `assets.skins`，按干员分组的一列（官方那一列在前，包的按 `(包 id, 时装 id)` 排）。
        /// 同一个 `<charId>|<skinId>` 由包 id 小的赢；外观 / 语音 / 战斗音效都换成 `/workshop-assets` 的绝对 URL。
        /// </summary>
        static bool MergeSkins(Dictionary<string, object> data, List<Pack> packs,
            Action<string, string, string, string, string, string> addError = null, Dictionary<string, object> report = null)
        {
            var withSkins = packs.Where(p => p.Skins != null && p.Skins.Count > 0).ToList();
            if (withSkins.Count == 0) return false;
            if (!(Get(data, "assets") is Dictionary<string, object> assets))
            {
                foreach (var pack in withSkins)
                    ReportError(report, pack.Id, "assets", "skins", "MANIFEST_MISSING",
                        "this pack declares 时装 (skins), but data/assets.json is missing — run `npm run assets` so the client has a manifest to extend");
                return false;
            }

            var byChar = new Dictionary<string, List<object>>(StringComparer.Ordinal);
            var claimed = new Dictionary<string, string>(StringComparer.Ordinal);
            var skinsByPack = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var pack in withSkins)
            {
                foreach (var rawSkin in pack.Skins)
                {
                    if (!(rawSkin is Dictionary<string, object> skin)) continue;
                    string charId = Get(skin, "charId") as string;
                    string skinId = Get(skin, "id") as string;
                    if (charId == null || skinId == null) continue;
                    string claimKey = charId + "|" + skinId;
                    if (claimed.TryGetValue(claimKey, out var skinHolder))
                    {
                        addError?.Invoke(pack.Id, "skins", claimKey, "SKIN_COLLISION", skinHolder,
                            "another pack (" + skinHolder + ") already ships the outfit \"" + skinId + "\" for \""
                            + charId + "\"; keep only one");
                        continue;
                    }
                    claimed[claimKey] = pack.Id;
                    skinsByPack[pack.Id] = (skinsByPack.TryGetValue(pack.Id, out var counted) ? (double)counted : 0) + 1;

                    var entry = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["pack"] = pack.Id,
                        ["id"] = skinId,
                        ["name"] = Get(skin, "name"),
                    };
                    if (skin.TryGetValue("series", out var series)) entry["series"] = series;
                    if (skin.TryGetValue("desc", out var desc)) entry["desc"] = desc;
                    if (Get(skin, "art") is Dictionary<string, object> art)
                    {
                        var artUrls = ArtEntryUrls(art, ArtTables["chars"], pack.Id);
                        if (artUrls.Count > 0) entry["art"] = artUrls;
                    }
                    if (Get(skin, "voices") is Dictionary<string, object> voices)
                    {
                        var voiceUrls = new Dictionary<string, object>(StringComparer.Ordinal);
                        foreach (var slotKv in voices)
                        {
                            if (!(slotKv.Value is List<object> paths)) continue;
                            voiceUrls[slotKv.Key] = paths.Select(p => (object)MediaUrl(pack.Id, p as string ?? "")).ToList();
                        }
                        entry["voices"] = voiceUrls;
                    }
                    if (Get(skin, "sfx") is Dictionary<string, object> sfx)
                    {
                        var sfxUrls = ArtEntryUrls(sfx, ArtTables["sfxUnits"], pack.Id);
                        if (sfxUrls.Count > 0) entry["sfx"] = sfxUrls;
                    }
                    if (!byChar.TryGetValue(charId, out var list)) byChar[charId] = list = new List<object>();
                    list.Add(entry);
                }
            }
            if (byChar.Count == 0) return false;
            foreach (var list in byChar.Values)
            {
                list.Sort((a, b) =>
                {
                    var left = (Dictionary<string, object>)a;
                    var right = (Dictionary<string, object>)b;
                    int byPack = string.CompareOrdinal(Get(left, "pack") as string, Get(right, "pack") as string);
                    return byPack != 0 ? byPack : string.CompareOrdinal(Get(left, "id") as string, Get(right, "id") as string);
                });
            }
            var previous = Get(assets, "skins") is Dictionary<string, object> existingSkins
                ? new Dictionary<string, object>(existingSkins, StringComparer.Ordinal)
                : new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in byChar)
            {
                var merged = previous.TryGetValue(kv.Key, out var rawList) && rawList is List<object> officialList
                    ? new List<object>(officialList) : new List<object>();
                merged.AddRange(kv.Value);
                previous[kv.Key] = merged;
            }
            data["assets"] = new Dictionary<string, object>(assets, StringComparer.Ordinal) { ["skins"] = previous };
            if (report != null && skinsByPack.Count > 0) report["skinsByPack"] = skinsByPack;
            return true;
        }

        /// <summary>
        /// `mergeWorkshopForms`：形态（clip set）并进 `assets.modForms[spineId][formName] = { pack, form }`；
        /// 同一个 `<spine id>|<形态名>` 由包 id 小的赢（`FORM_COLLISION`）。
        /// </summary>
        static bool MergeForms(Dictionary<string, object> data, List<Pack> packs,
            Action<string, string, string, string, string, string> addError = null, Dictionary<string, object> report = null)
        {
            var withForms = packs.Where(p => p.Forms != null && p.Forms.Count > 0).ToList();
            if (withForms.Count == 0) return false;
            if (!(Get(data, "assets") is Dictionary<string, object> assets))
            {
                foreach (var pack in withForms)
                    ReportError(report, pack.Id, "assets", "forms", "MANIFEST_MISSING",
                        "this pack declares forms (clip sets), but data/assets.json is missing — run `npm run assets` so the client has a manifest to extend");
                return false;
            }

            var bySpine = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            var claimed = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var pack in withForms)
            {
                foreach (var tableKv in pack.Forms)
                {
                    if (!(tableKv.Value is Dictionary<string, object> entries)) continue;
                    foreach (var idKv in entries)
                    {
                        if (!(idKv.Value is Dictionary<string, object> forms)) continue;
                        foreach (var kindKv in forms)
                        {
                            string claimKey = idKv.Key + "|" + kindKv.Key;
                            if (claimed.TryGetValue(claimKey, out var formHolder))
                            {
                                addError?.Invoke(pack.Id, "assets", "forms." + tableKv.Key + "." + idKv.Key + "." + kindKv.Key,
                                    "FORM_COLLISION", formHolder,
                                    "another pack (" + formHolder + ") already adds the form \"" + kindKv.Key
                                    + "\" on spine \"" + idKv.Key + "\"; the pack with the smaller id keeps it — rename the form, or let \""
                                    + formHolder + "\" drop it");
                                continue;
                            }
                            claimed[claimKey] = pack.Id;
                            if (!bySpine.TryGetValue(idKv.Key, out var bucket))
                                bySpine[idKv.Key] = bucket = new Dictionary<string, object>(StringComparer.Ordinal);
                            bucket[kindKv.Key] = new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["pack"] = pack.Id,
                                ["form"] = kindKv.Value,
                            };
                        }
                    }
                }
            }
            if (bySpine.Count == 0) return false;
            var previous = Get(assets, "modForms") is Dictionary<string, object> existingForms
                ? new Dictionary<string, object>(existingForms, StringComparer.Ordinal)
                : new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in bySpine)
            {
                var merged = previous.TryGetValue(kv.Key, out var rawForms) && rawForms is Dictionary<string, object> officialForms
                    ? new Dictionary<string, object>(officialForms, StringComparer.Ordinal)
                    : new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var formKv in kv.Value) merged[formKv.Key] = formKv.Value;
                previous[kv.Key] = merged;
            }
            data["assets"] = new Dictionary<string, object>(assets, StringComparer.Ordinal) { ["modForms"] = previous };
            return true;
        }

        /// <summary>`mergeWorkshopFx`：`fx.silentPhases` 并成 `assets.silentPhases` 的并集（排序）。</summary>
        static bool MergeFx(Dictionary<string, object> data, List<Pack> packs, Dictionary<string, object> report = null)
        {
            var withPhases = packs
                .Where(p => p.Fx != null && Get(p.Fx, "silentPhases") is List<object> list && list.Count > 0)
                .ToList();
            if (withPhases.Count == 0) return false;
            var kinds = new List<string>();
            foreach (var pack in withPhases)
            {
                foreach (var kind in (List<object>)Get(pack.Fx, "silentPhases"))
                    if (kind is string text && text.Length > 0 && !kinds.Contains(text)) kinds.Add(text);
            }
            if (!(Get(data, "assets") is Dictionary<string, object> assets))
            {
                foreach (var pack in withPhases)
                    ReportError(report, pack.Id, "assets", "fx", "MANIFEST_MISSING",
                        "this pack declares fx.silentPhases, but data/assets.json is missing — run `npm run assets` so the client has a manifest to extend");
                return false;
            }
            if (kinds.Count == 0) return false;
            var merged = Get(assets, "silentPhases") is List<object> existing
                ? new List<object>(existing) : new List<object>();
            foreach (var kind in kinds)
                if (!merged.Any(x => Equals(x, kind))) merged.Add(kind);
            merged.Sort((a, b) => string.CompareOrdinal(a as string ?? "", b as string ?? ""));
            data["assets"] = new Dictionary<string, object>(assets, StringComparer.Ordinal) { ["silentPhases"] = merged };
            return true;
        }

        /// <summary>`overlayContentFile` 的落点：`units` 是 `backups.units`，其余是 `data[file]`。</summary>
        static Dictionary<string, object> Container(Dictionary<string, object> root, string file, bool create)
        {
            if (file == "units")
            {
                if (!root.TryGetValue("backups", out var raw) || !(raw is Dictionary<string, object> backups))
                {
                    if (!create) return null;
                    backups = new Dictionary<string, object>(StringComparer.Ordinal);
                    root["backups"] = backups;
                }
                if (!backups.TryGetValue("units", out var rawUnits) || !(rawUnits is Dictionary<string, object> units))
                {
                    if (!create) return null;
                    units = new Dictionary<string, object>(StringComparer.Ordinal);
                    backups["units"] = units;
                }
                return units;
            }
            if (!root.TryGetValue(file, out var rawContainer) || !(rawContainer is Dictionary<string, object> container))
            {
                if (!create) return null;
                container = new Dictionary<string, object>(StringComparer.Ordinal);
                root[file] = container;
            }
            return container;
        }

        /// <summary>`mergeRecord`：字段级合并（整段替换 / 身份键列表 / 并集 / 递归）。</summary>
        static Dictionary<string, object> MergeRecord(Dictionary<string, object> baseRec, Dictionary<string, object> patch)
        {
            var output = new Dictionary<string, object>(baseRec, StringComparer.Ordinal);
            foreach (var kv in patch)
            {
                if (KeyedLists.TryGetValue(kv.Key, out var idKey) && kv.Value is List<object> patchList
                    && baseRec.TryGetValue(kv.Key, out var rawBaseList) && rawBaseList is List<object> baseList)
                {
                    output[kv.Key] = MergeKeyedList(baseList, patchList, idKey);
                    continue;
                }
                if (UnionLists.Contains(kv.Key) && kv.Value is List<object> unionPatch)
                {
                    var unionBase = baseRec.TryGetValue(kv.Key, out var rawUnionBase) && rawUnionBase is List<object> list
                        ? list : new List<object>();
                    output[kv.Key] = UnionList(unionBase, unionPatch);
                    continue;
                }
                if (kv.Value is List<object> || ReplaceKeys.Contains(kv.Key))
                {
                    output[kv.Key] = kv.Value;
                    continue;
                }
                output[kv.Key] = kv.Value is Dictionary<string, object> patchObj
                    && baseRec.TryGetValue(kv.Key, out var rawBaseObj) && rawBaseObj is Dictionary<string, object> baseObj
                    ? MergeRecord(baseObj, patchObj)
                    : kv.Value;
            }
            return output;
        }

        /// <summary>`mergeKeyedList`：按身份键逐条合并；任一侧有重复键就退回整段替换（JS 同）。</summary>
        static List<object> MergeKeyedList(List<object> baseList, List<object> patchList, string idKey)
        {
            static bool HasDuplicate(List<object> list, string key)
            {
                var seen = new HashSet<double>();
                foreach (var entry in list)
                {
                    if (!(entry is Dictionary<string, object> rec)) continue;
                    if (!rec.TryGetValue(key, out var raw) || !(raw is double index)) continue;
                    if (!seen.Add(index)) return true;
                }
                return false;
            }
            if (HasDuplicate(baseList, idKey) || HasDuplicate(patchList, idKey)) return patchList;

            var at = new Dictionary<double, int>();
            for (int i = 0; i < baseList.Count; i++)
            {
                if (baseList[i] is Dictionary<string, object> rec && rec.TryGetValue(idKey, out var raw) && raw is double index)
                    at[index] = i;
            }
            var output = new List<object>(baseList);
            var appended = new List<object>();
            foreach (var entry in patchList)
            {
                if (entry is Dictionary<string, object> rec && rec.TryGetValue(idKey, out var raw) && raw is double index
                    && at.TryGetValue(index, out var position))
                {
                    output[position] = MergeRecord((Dictionary<string, object>)baseList[position], rec);
                }
                else appended.Add(entry);
            }
            output.AddRange(appended);
            return output;
        }

        /// <summary>`unionList`：`base` 在前、原序不变，`patch` 里没有的按 `patch` 顺序追加；两边的重复都去掉。</summary>
        static List<object> UnionList(List<object> baseList, List<object> patchList)
        {
            var output = new List<object>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var value in baseList.Concat(patchList))
            {
                string key = value == null ? "\0null" : Wire.Stringify(value);
                if (seen.Add(key)) output.Add(value);
            }
            return output;
        }

        /// <summary>`unknownOverrideKeys`：覆盖只能写记录本来就有的字段（闭合世界）。</summary>
        static List<string> UnknownOverrideKeys(Dictionary<string, object> baseRec, Dictionary<string, object> patch)
            => patch.Keys.Where(key => !baseRec.ContainsKey(key)).ToList();
    }
}

