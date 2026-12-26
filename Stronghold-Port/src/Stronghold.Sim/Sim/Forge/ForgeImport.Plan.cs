// Stronghold.Sim / Forge/ForgeImport.Plan.cs
//
// `planForgeImport(files, opts)`（原工程 forgeImport.js 第 1085–2768 行）的移植 · 第一段：
//   * 包级字段（版本 / 名字 / 描述 / 作者 / 许可 / 依赖 / 冲突）、notices、顶层不认识的字段；
//   * art（chars / enemies / tokens / flat 表 / bondIcons / itemIcons）、voices / voiceLangs / skins、art.audio；
//   * 官方表 `table()` 缓存、`deriveChar`、`patchRecord`（覆盖声明的逐叶子补丁、盟约成员增删、技能对齐）。
// 第二段在 ForgeImport.Plan.Units.cs（官方技能索引 / 干员 / 棋子 / 敌人 / 内容表循环），
// 第三段在 ForgeImport.Plan.Tail.cs（盟约成员收尾 / id 改名 / kits / i18n / 面板 / 剩余文件 / 外观校验 / roles / meta）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    /// <summary>`planForgeImport(files, { id, contentId, dataDir, vanilla, scripts, parse })` 的入参。</summary>
    public sealed class ForgePlanOptions
    {
        public object Id;
        public string ContentId;
        public string DataDir;
        /// <summary>`{ manifest }`（原版 registry.vanillaAssets()）。</summary>
        public object Vanilla;
        public bool Scripts = true;
        /// <summary>C# 没有 acorn：始终 false（与原版 acorn 不可用同一条路径）。</summary>
        public bool Parse;
    }

    public sealed class ForgePlanResult
    {
        public Dictionary<string, object> meta;
        public List<string> roles = new List<string>();
    }

    public static partial class ForgeImport
    {
        static readonly string[] SKIP_TOP_KEYS = { "server", "routes", "assets", "forms", "fx", "variants", "behaviour", "playtest", "support", "combat", "layer" };
        static readonly Dictionary<string, string[]> SKIP_TOP = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["server"] = new[] { "这是服务端逻辑（会改协议或对局），不能导入。", "This is server logic (it would change the protocol or the match) and cannot be imported." },
            ["routes"] = new[] { "没有只读的 HTTP 路由这类插件，不能导入。", "There is no read-only HTTP-route plugin class, so this cannot be imported." },
            ["assets"] = new[] { "这是要替换的引擎资源容器（.spresources），不是一张能叠加的图，不能导入。", "This replaces an engine resource container (.spresources), not a picture the overlay can carry, so it cannot be imported." },
            ["forms"] = new[] { "这是动画形态的行为声明，不是素材文件，不能导入。", "This declares clip-set behaviour, not an asset file, so it cannot be imported." },
            ["fx"] = new[] { "这是特效相位的行为声明，不能导入。", "This declares effect-phase behaviour and cannot be imported." },
            ["variants"] = new[] { "这是引擎里的口径开关，不是模式数据，不能导入。", "This is an engine variant switch, not mode data, so it cannot be imported." },
            ["behaviour"] = new[] { "这是引擎里已经写死的行为开关，不能导入。", "This selects an engine behaviour switch and cannot be imported." },
            ["playtest"] = new[] { "这是试玩名单，不是可以带进对局的数据，不能导入。", "This is a playtest list, not data a match can load, so it cannot be imported." },
            ["support"] = new[] { "这是助战卡池规则，不是干员数据，不能导入。", "This is the assist-pool rule, not operator data, so it cannot be imported." },
            ["combat"] = new[] { "这是战斗引擎的开关，不是数据，不能导入。", "This is a combat-engine flag, not data, so it cannot be imported." },
            ["layer"] = new[] { "这是 Forge 的加载层声明，我们的清单没有这一格，不能导入。", "This is Forge's loader-layer flag. Our manifest has no such field, so it cannot be imported." },
        };
        static readonly HashSet<string> CONTENT_NAMES = new HashSet<string>(StringComparer.Ordinal)
        { "chess", "units", "items", "enemies", "stages", "waves", "tokens", "bosses", "factions", "garrisons", "bands", "bonds", "effects", "choices", "traits" };
        static readonly Dictionary<string, string> PATCH_TABLE = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["bonds"] = "bonds", ["enemies"] = "enemies", ["chess"] = "chess", ["items"] = "items", ["stages"] = "stages",
            ["waves"] = "waves", ["bands"] = "bands", ["effects"] = "effects", ["tokens"] = "tokens", ["garrisons"] = "garrisons",
            ["bosses"] = "bosses", ["factions"] = "factions", ["choices"] = "choices",
        };
        static readonly HashSet<string> CHAR_FIELDS = new HashSet<string>(StringComparer.Ordinal)
        { "avatar", "avatarE2", "portrait", "portraitE2", "illust" };
        static readonly Dictionary<string, string> PROFESSION_ALIAS = new Dictionary<string, string>(StringComparer.Ordinal)
        { ["DEFENDER"] = "TANK", ["HEAVY"] = "TANK", ["GUARDIAN"] = "TANK", ["VANGUARD"] = "PIONEER", ["GUARD"] = "WARRIOR" };
        static readonly HashSet<string> PROFESSIONS = new HashSet<string>(StringComparer.Ordinal)
        { "PIONEER", "WARRIOR", "TANK", "SNIPER", "CASTER", "MEDIC", "SUPPORT", "SPECIAL" };
        static readonly HashSet<string> MELEE = new HashSet<string>(StringComparer.Ordinal) { "TANK", "WARRIOR", "PIONEER" };
        static readonly Dictionary<string, HashSet<string>> RECORD_ENUMS = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal)
        {
            ["dmgType"] = new HashSet<string>(StringComparer.Ordinal) { "phys", "arts", "heal" },
            ["attackKind"] = new HashSet<string>(StringComparer.Ordinal) { "ranged", "melee", "heal", "none" },
            ["projectile"] = new HashSet<string>(StringComparer.Ordinal) { "arrow", "none", "bolt", "orb" },
            ["targetPriority"] = new HashSet<string>(StringComparer.Ordinal) { "fly", "lowestDef" },
        };
        static readonly HashSet<string> CHESS_KEEP = new HashSet<string>(StringComparer.Ordinal)
        {
            "chessId", "baseId", "goldenId", "isGolden", "tier", "identifier", "isHidden", "isDiy", "visible", "chessType",
            "shopSortId", "charId", "name", "appellation", "rarity", "profession", "subProfessionId", "subProfessionName", "position",
            "nationId", "bonds", "garrisonIds", "price", "sellPrice", "upgradeNum", "upgradeChessId", "status", "stats", "rangeGrid",
            "trait", "skill", "skills", "tags", "tokens", "talents", "dmgType", "attackKind", "projectile", "canHitFly",
            "targetPriority", "assets", "base", "backup", "workshop",
        };
        static readonly HashSet<string> SKILL_KEEP = new HashSet<string>(StringComparer.Ordinal)
        {
            "name", "duration", "spCost", "initSp", "bb", "desc", "default", "isDefault", "skillId", "id",
            "descRaw", "bbStr", "skillType", "spType", "durationType", "maxChargeTime", "increment", "trigger", "rangeGrid",
        };
        static readonly HashSet<string> SKILL_TYPES = new HashSet<string>(StringComparer.Ordinal) { "MANUAL", "AUTO", "PASSIVE" };
        static readonly HashSet<string> SP_TYPES = new HashSet<string>(StringComparer.Ordinal)
        { "INCREASE_WITH_TIME", "INCREASE_WHEN_ATTACK", "INCREASE_WHEN_TAKEN_DAMAGE", "ON_DEPLOY" };
        static readonly HashSet<string> DURATION_TYPES = new HashSet<string>(StringComparer.Ordinal) { "NONE", "AMMO" };
        static readonly HashSet<string> SCRIPT_EXT = new HashSet<string>(StringComparer.Ordinal)
        { ".js", ".mjs", ".cjs", ".ts", ".jsx", ".tsx" };
        static readonly Regex VOICE_SLOT = new Regex("^[A-Za-z][A-Za-z0-9]{0,31}$", RegexOptions.CultureInvariant);
        static readonly Dictionary<string, string> PANEL_REWRITE = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["root.overlays"] = "hud.right", ["root.guide"] = "stats.tab", ["screen.game.overlay"] = "hud.right",
            ["screen.game.shopCard"] = "hud.right", ["screen.game.bondStrip"] = "hud.right", ["screen.loadout.detail"] = "room.panel",
        };
        static readonly Dictionary<string, string> FORGE_PANEL_SLOT = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["screen.game.hud"] = "hud.right", ["screen.game.aside"] = "hud.right", ["screen.result.footer"] = "result.tab",
        };
        static readonly HashSet<string> DROP_TABLE = new HashSet<string>(StringComparer.Ordinal)
        { "chess", "units", "bonds", "bands", "items", "tokens", "garrisons" };

        static string DropTableKind(string name)
            => name == "chess" || name == "units" ? "operators"
                : name == "garrisons" ? "traits" : name;

        /// <summary>`forgeDisplaySlot(forgeSlot, { compatible, listensRoom })`。</summary>
        static Dictionary<string, object> ForgeDisplaySlot(string forgeSlot, bool compatible, bool listensRoom)
        {
            if (FORGE_PANEL_SLOT.TryGetValue(forgeSlot ?? "", out var mapped) && Manifests.UI_SLOT_IDS.Contains(mapped))
                return KitShared.M("slot", mapped, "assumed", false, "marker", PanelMarker(mapped), "suggested", mapped);
            string suggested = PANEL_REWRITE.TryGetValue(forgeSlot ?? "", out var rewrite) ? rewrite : "room.panel";
            if (!compatible) return KitShared.M("slot", null, "assumed", false, "marker", null, "suggested", suggested);
            if (forgeSlot == "root.guide" && listensRoom)
                return KitShared.M("slot", "room.panel", "assumed", true, "marker", "room", "suggested", "room.panel");
            if (Manifests.UI_SLOT_IDS.Contains(suggested))
                return KitShared.M("slot", suggested, "assumed", true, "marker", PanelMarker(suggested), "suggested", suggested);
            return KitShared.M("slot", null, "assumed", false, "marker", null, "suggested", suggested);
        }

        static string PanelMarker(string slot) => slot == "result.tab" ? "result" : slot == "room.panel" ? "room" : null;

        /// <summary>JS `[...s].length`：按码点计长。</summary>
        static int CpLen(string s)
        {
            int n = 0;
            for (int i = 0; i < s.Length; i++)
            {
                if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1])) i++;
                n++;
            }
            return n;
        }

        static string SliceCodePoints(string s, int max)
        {
            int n = 0;
            for (int i = 0; i < s.Length; i++)
            {
                if (n == max) return s.Substring(0, i);
                if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1])) i++;
                n++;
            }
            return s;
        }

        sealed partial class Planner
        {
            readonly ForgeFiles files;
            readonly ForgePlanOptions opts;
            Dictionary<string, object> pack;
            string baseId, recordNs, version, packName, description;
            object manifestArt;
            string packId;

            readonly HashSet<string> used = new HashSet<string>(StringComparer.Ordinal) { "pack.json" };
            readonly List<object> skipped = new List<object>();
            readonly List<object> assumed = new List<object>();
            readonly List<object> manualReasons = new List<object>();
            readonly Dictionary<string, double> dropped = new Dictionary<string, double>(StringComparer.Ordinal)
            {
                ["operators"] = 0, ["bonds"] = 0, ["bands"] = 0, ["items"] = 0, ["tokens"] = 0,
                ["traits"] = 0, ["kits"] = 0, ["panels"] = 0,
            };
            readonly HashSet<string> droppedIds = new HashSet<string>(StringComparer.Ordinal);
            static readonly HashSet<string> DROP_ID_KINDS = new HashSet<string>(StringComparer.Ordinal)
            { "operators", "bonds", "bands", "items", "tokens", "traits", "kits" };

            readonly List<object> notices = new List<object>();
            Dictionary<string, string> themeVars;
            readonly Dictionary<string, string> requires = new Dictionary<string, string>(StringComparer.Ordinal);
            readonly Dictionary<string, string> conflicts = new Dictionary<string, string>(StringComparer.Ordinal);
            readonly List<string> authors = new List<string>();
            string license = "";
            readonly string credits = "";

            readonly Dictionary<string, object> assets = new Dictionary<string, object>(StringComparer.Ordinal);
            readonly Dictionary<string, byte[]> media = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            readonly List<string> importedAssets = new List<string>();
            readonly List<string> rewrittenAssets = new List<string>();

            readonly List<object> patches = new List<object>();
            readonly List<object> operators = new List<object>();
            readonly List<object> enemyRecords = new List<object>();
            readonly List<object> gameplayRecords = new List<object>();
            readonly List<string> importedData = new List<string>();
            readonly List<string> rewrittenData = new List<string>();
            readonly HashSet<string> seenIds = new HashSet<string>(StringComparer.Ordinal);
            readonly HashSet<string> overrideKeys = new HashSet<string>(StringComparer.Ordinal);
            readonly List<object> genericKits = new List<object>();
            readonly List<object> panels = new List<object>();
            readonly List<object> manualPanels = new List<object>();
            readonly List<object> translations = new List<object>();
            readonly Dictionary<string, string> charIds = new Dictionary<string, string>(StringComparer.Ordinal);
            readonly Dictionary<string, string> enemyIds = new Dictionary<string, string>(StringComparer.Ordinal);
            readonly Dictionary<string, string> skillIds = new Dictionary<string, string>(StringComparer.Ordinal);
            Dictionary<string, string> recordIds = new Dictionary<string, string>(StringComparer.Ordinal);
            readonly Dictionary<string, object> recordTargets = new Dictionary<string, object>(StringComparer.Ordinal);
            readonly Dictionary<string, object> explicitKits = new Dictionary<string, object>(StringComparer.Ordinal);
            readonly Dictionary<string, string> chessCovered = new Dictionary<string, string>(StringComparer.Ordinal);
            readonly HashSet<string> packTokenIds = new HashSet<string>(StringComparer.Ordinal);
            readonly Dictionary<string, string> packUnitIds = new Dictionary<string, string>(StringComparer.Ordinal);
            readonly Dictionary<string, object> dataCache = new Dictionary<string, object>(StringComparer.Ordinal);
            readonly Dictionary<string, (HashSet<string> remove, HashSet<string> add)> bondEdits =
                new Dictionary<string, (HashSet<string>, HashSet<string>)>(StringComparer.Ordinal);
            readonly HashSet<string> officialNeeded = new HashSet<string>(StringComparer.Ordinal);
            readonly HashSet<string> derivedChars = new HashSet<string>(StringComparer.Ordinal);
            Dictionary<string, object> officialSkills;
            Func<string, List<object>, Dictionary<string, object>> deriveLocal;
            List<object> importedRulesDummy;
            Dictionary<string, object> importedRules;            Dictionary<string, object> scriptPlan;

            public Planner(ForgeFiles files, ForgePlanOptions opts)
            {
                this.files = files;
                this.opts = opts;
            }

            // ---- 报告 ------------------------------------------------------------------------------------

            void Skip(string path, string zh, string en, string code = null, string kind = null,
                Dictionary<string, object> extra = null)
            {
                var row = new Dictionary<string, object>(StringComparer.Ordinal) { ["path"] = path, ["zh"] = zh, ["en"] = en };
                if (!string.IsNullOrEmpty(code)) row["code"] = code;
                if (extra != null) foreach (var kv in extra) row[kv.Key] = kv.Value;
                skipped.Add(row);
                bool manual = code == "PLUGIN_FORGE_PANEL_SCRIPT" || code == "PLUGIN_FORGE_MOUNT"
                    || path == "pack.json:server" || path == "pack.json:serverModules" || path == "pack.json:routes"
                    || path == "pack.json:messages" || path == "pack.json:theme" || path == "pack.json:assets"
                    || (path.StartsWith("client.", StringComparison.Ordinal) && !path.StartsWith("client.panels", StringComparison.Ordinal));
                if (manual)
                {
                    var why = new Dictionary<string, object>(StringComparer.Ordinal) { ["path"] = path, ["zh"] = zh, ["en"] = en };
                    if (extra != null) foreach (var kv in extra) why[kv.Key] = kv.Value;
                    manualReasons.Add(why);
                }
                if (kind == null) return;
                NoteDrop(kind);
                if (!DROP_ID_KINDS.Contains(kind)) return;
                var segs = path.Split(':');
                string id = string.Join(":", segs.Skip(1)).Split('#')[0];
                if (id.Length > 0) droppedIds.Add(segs[0] + ":" + id);
            }

            void NoteDrop(string kind, double n = 1)
            {
                if (dropped.ContainsKey(kind) && n > 0) dropped[kind] += n;
            }

            void Assume(string what, string zh, string en)
            {
                if (assumed.Any(a => (string)Get(a, "what") == what)) return;
                assumed.Add(KitShared.M("what", what, "zh", zh, "en", en));
            }

            // ---- 素材 ------------------------------------------------------------------------------------

            void Remember(string src, string dest)
            {
                var buf = files.Get(src);
                if (media.TryGetValue(dest, out var existing))
                {
                    if (!existing.SequenceEqual(buf)) throw Fail("PLUGIN_FORGE_ZIP", dest + ": two pack files map to one path");
                    return;
                }
                media[dest] = buf;
            }

            void PutFileAt(IList<object> at, object rel)
            {
                var got = TakeMedia(files, used, rel, "image");
                if (got == null) { Skip(JsStr(rel), "声明了图片，但包里没有这个文件，没有导入。", "An image was declared, but that file is not in the pack, so it was not imported."); return; }
                if (got.error != null) { Skip(JsStr(rel), "图片扩展名 " + got.error + " 不能放进外观插件，没有导入。", "Image extension " + got.error + " cannot go in a cosmetic plugin, so it was not imported."); return; }
                SetAt(assets, at, got.dest);
                Remember(got.src, got.dest);
                importedAssets.Add(string.Join(".", at) + " ← " + got.src);
            }

            void PutImage(IList<object> container, string key, string[] field, object rel)
            {
                if (!Visual.IsAssetKey(key)) { Skip(string.Join(".", container) + "." + Slice80(JsStr(key)), "素材 id 不合规，没有导入。", "The asset id is not a valid key, so it was not imported."); return; }
                var at = new List<object>(container) { key };
                if (field != null) at.AddRange(field);
                PutFileAt(at, rel);
            }

            void PutAudio(IList<object> container, string key, string slot, object rels)
            {
                if (!Visual.IsAssetKey(key)) { Skip(string.Join(".", container) + "." + Slice80(JsStr(key)), "素材 id 不合规，没有导入。", "The asset id is not a valid key, so it was not imported."); return; }
                var list = (rels is List<object> listIn ? listIn : new List<object> { rels }).Where(r => r is string).ToList();
                var dests = new List<object>();
                foreach (var rel in list.Take(16))
                {
                    var got = TakeMedia(files, used, rel, "audio");
                    if (got == null || got.error != null)
                    {
                        Skip(JsStr(rel), "语音或音效文件不在包里，或扩展名不是 .mp3 / .ogg，没有导入。", "The voice or sound file is missing, or it is not .mp3 / .ogg, so it was not imported.");
                        continue;
                    }
                    dests.Add(got.dest);
                    Remember(got.src, got.dest);
                }
                if (dests.Count == 0) return;
                SetAt(assets, new List<object>(container) { key, slot }, dests.Count == 1 ? dests[0] : dests);
                importedAssets.Add(string.Join(".", container) + "." + key + "." + slot + " ← " + string.Join(", ", list.Take(dests.Count)));
            }

            void PutSpine(IList<object> container, string key, string[] field, object specRaw)
            {
                if (!IsObj(specRaw) || !(Get(specRaw, "skel") is string))
                {
                    Skip(string.Join(".", container) + "." + key, "模型声明不完整（需要 skel），没有导入。", "The model declaration is incomplete (skel is required), so it was not imported.");
                    return;
                }
                string skelRel = (string)Get(specRaw, "skel");
                var skel = TakeMedia(files, used, skelRel, "spine");
                object atlasRel = Get(specRaw, "atlas") is string atlasStr ? atlasStr : Regex.Replace(skelRel, "\\.skel$", ".atlas", RegexOptions.IgnoreCase);
                var atlas = TakeMedia(files, used, atlasRel, "spine");
                if (skel == null || skel.error != null || skel.dest != null && Manifests.ExtOf(skel.dest) != ".skel"
                    || atlas == null || atlas.error != null || Manifests.ExtOf(atlas.dest) != ".atlas")
                {
                    Skip(skelRel, "模型的 skel 或 atlas 不在包里，没有导入。", "The model's skel or atlas is not in the pack, so it was not imported.");
                    return;
                }
                string dir = Regex.Replace(skel.dest, "[^/]*$", "");
                string name = skel.dest.Substring(dir.Length, skel.dest.Length - dir.Length - ".skel".Length);
                string atlasDest = dir + name + ".atlas";
                if (atlas.dest != atlasDest)
                {
                    Skip(skelRel, "atlas 必须和 skel 同目录同名，没有导入这个模型。", "The atlas must sit next to the skel with the same name, so this model was not imported.");
                    return;
                }
                var textures = new List<object>();
                var declared = Get(specRaw, "textures") is List<object> texList
                    ? texList
                    : new List<object> { Regex.Replace(skelRel, "\\.skel$", ".png", RegexOptions.IgnoreCase) };
                foreach (var rel in declared)
                {
                    var page = TakeMedia(files, used, rel, "image");
                    if (page == null || page.error != null)
                    {
                        Skip(JsStr(rel), "模型的贴图页不在包里，没有导入这个模型。", "A model page is not in the pack, so this model was not imported.");
                        return;
                    }
                    if (!page.dest.StartsWith(dir, StringComparison.Ordinal))
                    {
                        Skip(JsStr(rel), "模型的贴图页必须和 skel 在同一目录，没有导入。", "A model page must sit in the skel's folder, so this model was not imported.");
                        return;
                    }
                    textures.Add(page.dest);
                    Remember(page.src, page.dest);
                }
                Remember(skel.src, skel.dest);
                Remember(atlas.src, atlas.dest);
                var value = KitShared.M("skel", skel.dest, "atlas", atlasDest);
                if (textures.Count > 0) value["textures"] = textures;
                if (Equals(Get(specRaw, "pma"), true)) value["pma"] = true;
                var at = new List<object>(container) { key };
                at.AddRange(field);
                SetAt(assets, at, value);
                if (Get(specRaw, "anims") != null)
                    Assume("spine-anims", "模型上的 anims 没有照抄：剪辑由 plugin.lock.json 从骨架里读。", "anims on a model were not copied: clip data is read from the skeleton into plugin.lock.json.");
                importedAssets.Add(string.Join(".", at) + " ← " + skel.src);
            }

            void PutVoices(string tableName, IList<object> container, object blockRaw)
            {
                if (!IsObj(blockRaw)) return;
                foreach (var kv in (Dictionary<string, object>)blockRaw)
                {
                    if (!IsObj(kv.Value)) continue;
                    foreach (var slot in (Dictionary<string, object>)kv.Value)
                    {
                        if (!VOICE_SLOT.IsMatch(slot.Key))
                        {
                            Skip(tableName + "." + kv.Key + "." + slot.Key, "语音槽位名字不符合规则，没有导入。", "The voice-slot name does not match the rule, so it was not imported.");
                            continue;
                        }
                        PutAudio(container, kv.Key, slot.Key, slot.Value);
                    }
                }
            }

            void PutTrack(IList<object> at, object rel, string label)
            {
                object file = rel is string ? rel : IsObj(rel) && Get(rel, "loop") is string ? Get(rel, "loop") : null;
                if (file == null) { Skip(label, "音乐要是文件路径，或 { loop }，没有导入。", "Music must be a file path or { loop }, so it was not imported."); return; }
                var got = TakeMedia(files, used, file, "audio");
                if (got == null || got.error != null) { Skip(label, "音乐文件不在包里，或扩展名不是 .mp3 / .ogg，没有导入。", "The music file is missing, or it is not .mp3 / .ogg, so it was not imported."); return; }
                var track = KitShared.M("loop", got.dest);
                Remember(got.src, got.dest);
                if (IsObj(rel) && Get(rel, "intro") is string)
                {
                    var intro = TakeMedia(files, used, Get(rel, "intro"), "audio");
                    if (intro == null || intro.error != null) Skip(label + "#intro", "intro 音轨不在包里，没有写入 intro。", "The intro track is not in the pack, so intro was not written.");
                    else { track["intro"] = intro.dest; Remember(intro.src, intro.dest); }
                }
                SetAt(assets, at, track);
                importedAssets.Add(string.Join(".", at) + " ← " + got.src);
            }

            // ---- 官方表 ----------------------------------------------------------------------------------

            public Dictionary<string, object> Table(string name)
            {
                if (dataCache.TryGetValue(name, out var cached)) return cached as Dictionary<string, object>;
                object json = null;
                if (!string.IsNullOrEmpty(opts.DataDir))
                {
                    string file = name == "units" ? "backups.json" : name == "modes" ? "config.json" : name + ".json";
                    try { json = Json.Parse(File.ReadAllText(Path.Combine(opts.DataDir, file))); }
                    catch { json = null; }
                    if (name == "units") json = Get(json, "units");
                    if (name == "modes") json = Get(json, "modes");
                }
                dataCache[name] = json;
                return json as Dictionary<string, object>;
            }

            void DeriveCharInit()
            {
                // 原版 localOfficialUnits(dataDir)：读本地 .cache/gamedata 的 character/skill/range/excel 表。
                if (string.IsNullOrEmpty(opts.DataDir)) return;
                deriveLocal = Stronghold.Sim.OfficialUnits.LocalOfficialUnits(opts.DataDir);
            }

            public Dictionary<string, object> DeriveChar(string id, object tierRaw)
            {
                if (deriveLocal == null)
                    throw new Exception("Local official character/skill/range tables unavailable (no dataDir).");
                double tier = tierRaw is double t ? t : 6;
                var config = Table("config");
                object econ = null;
                var statusTable = Get(Get(config, "economy"), "chessStatus");
                if (statusTable is Dictionary<string, object> st && st.TryGetValue(JsStr(tier), out var stv)) econ = stv;
                if (econ == null && tier == 7) econ = ChessAuthoring.TIER7["status"];
                if (econ == null) throw new Exception("Missing economy training defaults for tier " + JsStr(tier) + ".");
                officialNeeded.Add(id);
                var got = deriveLocal(id, new List<object> { Get(econ, "normal"), Get(econ, "golden") });
                derivedChars.Add(id);
                importedData.Add(id + ": derived from local official tables (" + Get(got, "version") + "); full potential, tier "
                    + JsStr(tier) + " economy training; pack overrides retained.");
                return Get(got, "unit") as Dictionary<string, object>;
            }

            bool InstalledChar(object id)
            {
                if (!(id is string s) || s.Length == 0) return false;
                var units = Table("units");
                if (units != null && units.ContainsKey(s)) return true;
                var chess = Table("chess");
                return chess != null && chess.Values.Any(c => Equals(Get(c, "charId"), s));
            }

            // ---- 覆盖声明（patchRecord）--------------------------------------------------------------------

            void NoteBond(string bondId, string kind, string chessId)
            {
                if (!bondEdits.TryGetValue(bondId, out var edit))
                {
                    edit = (new HashSet<string>(StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal));
                    bondEdits[bondId] = edit;
                }
                (kind == "remove" ? edit.remove : edit.add).Add(chessId);
            }

            void PatchRecord(string file, string id, Dictionary<string, object> partial)
            {
                var prefix = file == "units" ? new List<object> { "units", id } : new List<object>();
                object vanillaRecRaw = file == "units" ? Get(Table("units"), id) : Get(Table(file), id);
                if (!IsObj(vanillaRecRaw))
                {
                    Skip(file + ":" + id, "覆盖声明指向的官方记录不存在，没有改。", "The override names an official record that does not exist, so nothing was changed.");
                    return;
                }
                var vanillaRec = (Dictionary<string, object>)vanillaRecRaw;
                var source = new Dictionary<string, object>(partial, StringComparer.Ordinal);
                var forced = new List<LeafOp>();
                bool skillHeld = false;
                if (file == "chess" && (IsObj(partial.ContainsKey("skill") ? partial["skill"] : null) || partial.ContainsKey("skills") && partial["skills"] is List<object>))
                {
                    var aligned = AlignChessSkills(vanillaRec, partial);
                    if (aligned.drop)
                    {
                        Skip(file + ":" + id, aligned.zh, aligned.en);
                        return;
                    }
                    source = aligned.rest;
                    var past = aligned.ops.SelectMany(op => NumbersPastBound(op.value, string.Join(".", op.path))).ToList();
                    if (past.Count > 0)
                    {
                        skillHeld = true;
                        Skip(file + ":" + id + "#skill",
                            "skill / skills 里的数超出 ±" + JsStr(Limit("number")) + "（" + string.Join("；", past.Take(6)) + "），没有写进游戏数据。",
                            "A number in skill / skills is outside ±" + JsStr(Limit("number")) + " (" + string.Join("; ", past.Take(6)) + "), so it was not written into game data.");
                    }
                    else forced.AddRange(aligned.ops);
                }
                bool listedHeld = false;
                void KeepKnown(string field, string tableName, string labelZh, string labelEn)
                {
                    if (!(source.TryGetValue(field, out var fv) && fv is List<object>)) return;
                    var knownTable = Table(tableName) ?? new Dictionary<string, object>(StringComparer.Ordinal);
                    var unknown = new List<string>();
                    var known = new List<string>();
                    foreach (var item in (List<object>)source[field])
                    {
                        string key = item is string s ? s : "";
                        if (key.Length == 0 || !knownTable.ContainsKey(key)) unknown.Add(SliceChars(item ?? "", 40));
                        else if (!known.Contains(key)) known.Add(key);
                    }
                    if (unknown.Count == 0) return;
                    listedHeld = true;
                    Skip(file + ":" + id + "#" + field,
                        "「" + string.Join("、", unknown.Take(6)) + "」在本安装里没有这条" + labelZh + "，没有写进 " + field + "。",
                        "\"" + string.Join(", ", unknown.Take(6)) + "\" is not a " + labelEn + " in this installation, so it was not written into " + field + ".");
                    if (known.Count > 0) source[field] = known.Cast<object>().ToList();
                    else source.Remove(field);
                }
                if (file == "chess")
                {
                    if (source.TryGetValue("bonds", out var bondsRaw) && bondsRaw is List<object> bondsList)
                    {
                        var bondTable = Table("bonds") ?? new Dictionary<string, object>(StringComparer.Ordinal);
                        var unknown = new List<string>();
                        var known = new List<string>();
                        foreach (var item in bondsList)
                        {
                            string key = item is string s ? s : "";
                            if (key.Length == 0 || !bondTable.ContainsKey(key)) unknown.Add(SliceChars(item ?? "", 40));
                            else if (!known.Contains(key)) known.Add(key);
                        }
                        if (unknown.Count > 0)
                        {
                            listedHeld = true;
                            Skip(file + ":" + id + "#bonds",
                                "「" + string.Join("、", unknown.Take(6)) + "」在本安装里没有这条盟约，没有写进 bonds。",
                                "\"" + string.Join(", ", unknown.Take(6)) + "\" is not a bond in this installation, so it was not written into bonds.");
                            if (known.Count > 0) source["bonds"] = known.Cast<object>().ToList();
                            else source.Remove("bonds");
                        }
                        if (known.Count > 0)
                        {
                            var official = Get(vanillaRec, "bonds") is List<object> ob
                                ? ob.Where(x => x is string).Select(x => (string)x).ToList()
                                : new List<string>();
                            var droppedBonds = official.Where(x => !known.Contains(x)).ToList();
                            var joined = known.Where(x => !official.Contains(x)).ToList();
                            if (droppedBonds.Count > 0)
                            {
                                listedHeld = true;
                                Skip(file + ":" + id + "#bonds-off",
                                    "写入的 bonds 去掉了官方盟约「" + string.Join("、", droppedBonds.Take(6)) + "」，已把 " + id + " 从这些盟约的 members 和 visibleMembers 里去掉。",
                                    "The written bonds list drops the official bond \"" + string.Join(", ", droppedBonds.Take(6)) + "\", so " + id + " was removed from those bonds' members and visibleMembers.");
                                foreach (var b in droppedBonds) NoteBond(b, "remove", id);
                            }
                            if (joined.Count > 0)
                            {
                                listedHeld = true;
                                Skip(file + ":" + id + "#bonds-on",
                                    "写入的 bonds 加上了官方盟约「" + string.Join("、", joined.Take(6)) + "」，已把 " + id + " 加进这些盟约的 members 和 visibleMembers。",
                                    "The written bonds list adds the official bond \"" + string.Join(", ", joined.Take(6)) + "\", so " + id + " was added to those bonds' members and visibleMembers.");
                                foreach (var b in joined) NoteBond(b, "add", id);
                            }
                        }
                    }
                    KeepKnown("garrisonIds", "garrisons", "驻守", "garrison");
                    foreach (var field in new[] { "backup", "chessType", "status" })
                    {
                        if (!source.ContainsKey(field) || source[field] == null || SameJson(source[field], vanillaRec.ContainsKey(field) ? vanillaRec[field] : null)) continue;
                        listedHeld = true;
                        Skip(file + ":" + id + "#" + field,
                            "「" + field + "」沿用本安装的官方记录（替身、棋子类型和晋升由这里的数据决定），包里的值没有写入。",
                            "\"" + field + "\" stays on the official record (the stand-in, the chess type and the promotion belong to this installation), so the pack's value was not written.");
                        source.Remove(field);
                    }
                }
                if (file == "bonds")
                {
                    KeepKnown("members", "chess", "棋子", "chess piece");
                    KeepKnown("visibleMembers", "chess", "棋子", "chess piece");
                }
                if (file == "garrisons" && IsObj(Get(source, "bbStr")))
                {
                    var bondTable = Table("bonds") ?? new Dictionary<string, object>(StringComparer.Ordinal);
                    Dictionary<string, object> bb = null;
                    foreach (var key in new[] { "bond", "bond_id" })
                    {
                        string raw = Get(bb ?? Get(source, "bbStr"), key) as string;
                        if (raw == null) continue;
                        var unknown = new List<string>();
                        var seenTok = new HashSet<string>(StringComparer.Ordinal);
                        foreach (var token in raw.Split(','))
                        {
                            string t = token.Trim();
                            if (t.Length == 0 || seenTok.Contains(t)) continue;
                            seenTok.Add(t);
                            if (!bondTable.ContainsKey(t)) unknown.Add(Slice80(t));
                        }
                        if (unknown.Count == 0) continue;
                        listedHeld = true;
                        Skip(file + ":" + id + "#bbStr." + key,
                            "「" + string.Join("、", unknown.Take(6)) + "」不是盟约 id，bbStr." + key + " 的记号列表会因此改变，这个字段没有写入。",
                            "\"" + string.Join(", ", unknown.Take(6)) + "\" is not a bond id, so the bbStr." + key + " token list would change and that field was not written.");
                        if (bb == null) bb = new Dictionary<string, object>((Dictionary<string, object>)Get(source, "bbStr"), StringComparer.Ordinal);
                        bb.Remove(key);
                    }
                    if (bb != null)
                    {
                        var next = new Dictionary<string, object>(source, StringComparer.Ordinal) { ["bbStr"] = bb };
                        source = next;
                    }
                }
                var notes = new List<string>();
                var unsupported = new List<string>();
                var leaves = new List<LeafOp>();
                LeafOps(vanillaRec, source, prefix, leaves, notes, unsupported);
                foreach (var op in forced)
                {
                    var path = new List<object>(prefix);
                    path.AddRange(op.path.Cast<object>());
                    leaves.Add(new LeafOp { path = path.Select(JsStr).ToList(), value = op.value });
                }
                string dataFile = file == "units" ? "backups" : file;
                foreach (var leaf in leaves)
                {
                    if (file == "units") patches.Add(KitShared.M("op", "set", "file", "backups", "path", leaf.path.Cast<object>().ToList(), "value", leaf.value));
                    else patches.Add(KitShared.M("op", "set", "file", dataFile, "id", id, "path", leaf.path.Cast<object>().ToList(), "value", leaf.value));
                }
                if (leaves.Count > 0) importedData.Add(file + ":" + id + " → " + JsStr(leaves.Count) + " set");
                else if (unsupported.Count == 0 && !skillHeld && !listedHeld)
                    Skip(file + ":" + id, "没有类型对得上的字段，没有改这条官方记录。", "No field kept its type, so this official record was not changed.");
                if (unsupported.Count > 0)
                    Skip(file + ":" + id + "#" + unsupported[0],
                        "数组「" + unsupported[0] + "」要按 index 合并（talents / talentsBase）。这一版不整块替换，也没有逐项改。",
                        "The array \"" + unsupported[0] + "\" is merged by index (talents / talentsBase). This version neither replaces it wholesale nor edits its items.");
                if (notes.Count > 0)
                    Skip(file + ":" + id + "#" + string.Join(",", notes.Take(3)), "有些字段对不上官方记录的类型或路径，那些字段没有改。", "Some fields did not match the official type or path, so those fields were not changed.");
            }
        }
    }
}
