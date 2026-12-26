// Stronghold.Sim / Forge/ForgeImport.Plan.Pack.cs
//
// `planForgeImport` 第一段：入口与包级字段（原工程 forgeImport.js 1085–1520 行）：
// pack.json 读取与 id、版本 / 名字 / 描述 / 作者 / 许可、notices、dependencies / conflicts、
// behaviour、顶层不认识的字段、art / bondIcons / itemIcons、voices / voiceLangs / skins、art.audio。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class ForgeImport
    {
        sealed partial class Planner
        {
            public ForgePlanResult Run()
            {
                if (!files.Has("pack.json")) throw Fail("PLUGIN_FORGE_INPUT", "no pack.json");
                if (!(ReadJsonBuf(files.Get("pack.json"), "pack.json") is Dictionary<string, object> pk))
                    throw Fail("PLUGIN_FORGE_INPUT", "pack.json is not an object");
                pack = pk;
                baseId = ForgeIdToPluginId(Truthy(opts.Id) ? opts.Id : Get(pack, "id"));
                if (baseId == null)
                    throw Fail("PLUGIN_FORGE_ID", "pack id \"" + SliceChars(JsStr(Get(pack, "id") ?? ""), 40) + "\"");
                recordNs = !string.IsNullOrEmpty(opts.ContentId) && Manifests.IsPluginId(opts.ContentId) ? opts.ContentId : baseId;
                packId = Get(pack, "id") is string pid && pid.Length > 0 ? pid : baseId;

                string semver = SemverOf(Get(pack, "version"));
                version = semver ?? "0.1.0";
                if (semver == null)
                    Assume("version", "版本「" + SliceChars(JsStr(Get(pack, "version") ?? ""), 40) + "」不是语义化版本，写成 " + version + "。",
                        "Version \"" + SliceChars(JsStr(Get(pack, "version") ?? ""), 40) + "\" is not semver, so it was written as " + version + ".");
                string rawName = Get(pack, "name") as string;
                packName = !string.IsNullOrEmpty(rawName) && rawName.Trim().Length > 0
                    ? SliceChars(rawName.Trim(), 60) : baseId;
                description = Get(pack, "description") is string descText ? SliceChars(descText.Trim(), 500) : "";

                manifestArt = Get(opts.Vanilla, "manifest");
                var spa = Get(pack, "author");
                if (spa is string authorText && authorText.Trim().Length > 0) authors.Add(SliceChars(authorText.Trim(), 80));
                license = Get(pack, "license") is string licText ? SliceChars(licText.Trim(), 80) : "";
                packId = Get(pack, "id") is string packIdText && packIdText.Length > 0 ? packIdText : baseId;

                ReadNotices();
                ReadDependencies();
                ReadBehaviour();
                ReadTopLevel();
                ReadArt();
                ReadSkins();

                DeclareGameplay();
                DeriveCharInit();
                ContentLoop();
                return Result();
            }

            // ---- notices（1135–1165）-----------------------------------------------------------------

            void ReadNotices()
            {
                if (!IsObj(Get(pack, "notices"))) return;
                try
                {
                    var notes = (Dictionary<string, object>)Get(pack, "notices");
                    string annKey = notes.ContainsKey("announcement") && notes["announcement"] != null ? "announcement"
                        : notes.ContainsKey("announcements") && notes["announcements"] != null ? "announcements" : null;
                    if (annKey == "announcement" && notes.ContainsKey("announcements") && notes["announcements"] != null)
                    {
                        TouchNotice(files, used, notes["announcements"]);
                        Skip("notices.announcements", "同时有 announcement 和 announcements，只使用 announcement。", "Both announcement and announcements are set; only announcement is used.");
                    }
                    if (annKey != null)
                    {
                        var loaded = ReadNoticeDoc(files, used, notes[annKey]);
                        Dictionary<string, object> built = null;
                        if (!loaded.missing)
                        {
                            object doc = loaded.json != null ? loaded.json : (loaded.text != null ? loaded.text : null);
                            built = AnnouncementFrom(doc);
                        }
                        if (built != null) notices.Add(built);
                        else Skip("notices." + annKey, "公告写不成一条纯文本公告，没有写入。", "The announcement does not become one plain-text notice, so it was not written.");
                    }
                    if (notes.ContainsKey("credits") && notes["credits"] != null)
                    {
                        var loaded = ReadNoticeDoc(files, used, notes["credits"]);
                        Dictionary<string, object> built = null;
                        if (!loaded.missing)
                        {
                            object doc = loaded.json != null ? loaded.json : (loaded.text != null ? loaded.text : null);
                            built = CreditsFrom(doc);
                        }
                        if (built != null) notices.Add(built);
                        else Skip("notices.credits", "鸣谢写不成一条纯文本公告，没有写入。", "The credits do not become one plain-text notice, so they were not written.");
                    }
                    foreach (var k in notes.Keys.ToList())
                    {
                        if (k == "announcement" || k == "announcements" || k == "credits") continue;
                        TouchNotice(files, used, notes[k]);
                        Skip("notices." + k, "我们的导入器不认识这种公告，没有导入。", "The importer does not know this notice, so it was not imported.");
                    }
                }
                catch (ForgeImportError) { throw; }
                catch { Skip("notices", "公告或鸣谢读不了，没有写入清单。", "Announcements or credits could not be read, so they were not written into the manifest."); }
                if (notices.Count > 0)
                    Assume("notices-text", "公告按纯文本导入：标题合并版本、日期与摘要，正文按节换行，鸣谢单独一条；超过 80/2000 字的文字截短。",
                        "Notices import as plain text: title combines version, date and summary, sections become lines, and credits are separate; titles/bodies are truncated at 80/2000 characters.");
            }

            // ---- dependencies / conflicts（1169–1185）------------------------------------------------

            void ReadDependencies()
            {
                foreach (var pair in new[] { ("dependencies", requires), ("conflicts", conflicts) })
                {
                    if (!pack.ContainsKey(pair.Item1) || pack[pair.Item1] == null) continue;
                    if (!(pack[pair.Item1] is List<object> list))
                    {
                        Skip("pack.json:" + pair.Item1, "依赖声明不是列表，没有导入。", "The dependency declaration is not a list, so it was not imported.");
                        continue;
                    }
                    foreach (var item in list)
                    {
                        object rawId = IsObj(item) ? Get(item, "id") : item;
                        string pid = ForgeIdToPluginId(rawId);
                        string range = IsObj(item) && RangeOk(Get(item, "range")) ? JsStr(Get(item, "range")).Trim() : "*";
                        if (pid == null)
                        {
                            Skip(pair.Item1 + ":" + SliceChars(JsStr(rawId ?? ""), 40), "这个 id 变不成插件 id，没有写成依赖。", "This id cannot become a plugin id, so it was not written as a dependency.");
                            continue;
                        }
                        if (IsObj(item) && Get(item, "range") != null && !RangeOk(Get(item, "range")))
                            Assume("range-" + pid, "「" + pid + "」的版本范围写不进我们的清单，改成 *。", "The version range of \"" + pid + "\" does not fit our manifest, so it was written as *.");
                        pair.Item2[pid] = range;
                    }
                }
            }

            void ReadBehaviour()
            {
                var read = Rules.ReadForgeBehaviour(Get(pack, "behaviour"));
                foreach (var row in Get(read, "skipped") as List<object> ?? new List<object>())
                    Skip((string)Get(row, "path"), (string)Get(row, "zh"), (string)Get(row, "en"));
                importedRules = Get(read, "rules") as Dictionary<string, object>;
            }

            // ---- 顶层字段（1190–1205）-----------------------------------------------------------------

            void ReadTopLevel()
            {
                foreach (var key in SKIP_TOP_KEYS)
                {
                    if (!pack.ContainsKey(key) || pack[key] == null) continue;
                    if (key == "fx" && IsObj(pack["fx"]) && Get(pack["fx"], "silentPhases") is List<object>) continue;
                    if (key == "behaviour") continue;
                    if (key == "combat" && !Equals(pack["combat"], true)) continue;
                    if (key == "combat" && ImportedRulesDict() != null) continue;                    var texts = SKIP_TOP[key];
                    Skip("pack.json:" + key, texts[0], texts[1]);
                }
                var known = new HashSet<string>(StringComparer.Ordinal)
                {
                    "id", "name", "version", "author", "license", "description", "gameVersion", "game", "api", "content",
                    "overrides", "voices", "voiceLangs", "bondIcons", "itemIcons", "art", "skins", "operators", "i18n",
                    "notices", "target", "dependencies", "conflicts", "client",
                };
                foreach (var k in SKIP_TOP_KEYS) known.Add(k);
                foreach (var key in pack.Keys.ToList())
                {
                    if (known.Contains(key)) continue;
                    Skip("pack.json:" + key, "我们的导入器不认识这个字段，没有导入。", "The importer does not know this field, so it was not imported.");
                }
                object target = Get(pack, "target");
                if (target != null && !Equals(target, "forge"))
                    Skip("pack.json:target",
                        "目标引擎是「" + SliceChars(JsStr(target), 40) + "」，不是我们这一份。能对上的数据仍会导入，对不上的留在报告里。",
                        "The pack targets \"" + SliceChars(JsStr(target), 40) + "\", not this game. Pieces that map are still imported; the rest stay in the report.");
            }

            Dictionary<string, object> ImportedRulesDict() => importedRules;

            // ---- art / 素材（1284–1374）---------------------------------------------------------------

            void ReadArt()
            {
                var art = IsObj(Get(pack, "art")) ? (Dictionary<string, object>)Get(pack, "art") : new Dictionary<string, object>(StringComparer.Ordinal);
                if (IsObj(Get(art, "chars")))
                {
                    foreach (var kv in (Dictionary<string, object>)Get(art, "chars"))
                    {
                        if (!IsObj(kv.Value)) continue;
                        var rec = (Dictionary<string, object>)kv.Value;
                        foreach (var field in CHAR_FIELDS)
                            if (rec.TryGetValue(field, out var v) && v is string) PutImage(new List<object> { "chars" }, kv.Key, new[] { field }, v);
                        var spine = Get(rec, "spine");
                        if (IsObj(spine))
                        {
                            if (IsObj(Get(spine, "front"))) PutSpine(new List<object> { "chars" }, kv.Key, new[] { "spine", "front" }, Get(spine, "front"));
                            if (IsObj(Get(spine, "back"))) PutSpine(new List<object> { "chars" }, kv.Key, new[] { "spine", "back" }, Get(spine, "back"));
                        }
                        foreach (var k in rec.Keys.ToList())
                            if (!CHAR_FIELDS.Contains(k) && k != "spine")
                                Skip("art.chars." + kv.Key + "." + k,
                                    "外观叠加没有这个立绘字段（可用的：avatar、avatarE2、portrait、portraitE2、illust、spine），没有导入。",
                                    "The cosmetic overlay takes no such portrait field (it has avatar, avatarE2, portrait, portraitE2, illust and spine), so it was not imported.");
                    }
                }
                if (IsObj(Get(art, "enemies")))
                {
                    foreach (var kv in (Dictionary<string, object>)Get(art, "enemies"))
                    {
                        if (!IsObj(kv.Value)) continue;
                        var rec = (Dictionary<string, object>)kv.Value;
                        if (Get(rec, "icon") is string) PutImage(new List<object> { "enemies" }, kv.Key, new[] { "icon" }, Get(rec, "icon"));
                        if (IsObj(Get(rec, "spine"))) PutSpine(new List<object> { "enemies" }, kv.Key, new[] { "spine" }, Get(rec, "spine"));
                    }
                }
                if (IsObj(Get(art, "tokens")))
                {
                    foreach (var kv in (Dictionary<string, object>)Get(art, "tokens"))
                    {
                        if (!IsObj(kv.Value)) continue;
                        var rec = (Dictionary<string, object>)kv.Value;
                        if (Get(rec, "avatar") is string) PutImage(new List<object> { "tokens" }, kv.Key, new[] { "avatar" }, Get(rec, "avatar"));
                        if (IsObj(Get(rec, "spine"))) PutSpine(new List<object> { "tokens" }, kv.Key, new[] { "spine" }, Get(rec, "spine"));
                        if (Get(rec, "owner") != null)
                            Skip("art.tokens." + kv.Key + ".owner", "token 的 owner 不是素材，没有导入。", "A token's owner is not an asset, so it was not imported.");
                    }
                }
                var flatArt = new (string table, object[] container)[]
                {
                    ("skills", new object[] { "skills" }), ("bonds", new object[] { "bonds" }), ("bands", new object[] { "bands" }),
                    ("items", new object[] { "items" }), ("modules", new object[] { "modules" }), ("ui", new object[] { "ui" }),
                    ("profSub", new object[] { "prof", "sub" }),
                };
                foreach (var (table, container) in flatArt)
                {
                    if (!IsObj(Get(art, table))) continue;
                    foreach (var kv in (Dictionary<string, object>)Get(art, table))
                        if (kv.Value is string) PutImage(new List<object>(container), kv.Key, null, kv.Value);
                }
                if (IsObj(Get(pack, "bondIcons")))
                {
                    foreach (var kv in (Dictionary<string, object>)Get(pack, "bondIcons"))
                    {
                        if (IsObj(Get(art, "bonds")) && ((Dictionary<string, object>)Get(art, "bonds")).ContainsKey(kv.Key))
                        {
                            Skip("bondIcons." + kv.Key, "同一个盟约已经在 art.bonds 里，bondIcons 这一条没有再导入。", "That bond is already in art.bonds, so this bondIcons entry was not imported again.");
                            continue;
                        }
                        if (kv.Value is string) PutImage(new List<object> { "bonds" }, kv.Key, null, kv.Value);
                    }
                }
                if (IsObj(Get(pack, "itemIcons")))
                    foreach (var kv in (Dictionary<string, object>)Get(pack, "itemIcons"))
                        if (kv.Value is string) PutImage(new List<object> { "items" }, kv.Key, null, kv.Value);

                ReadVoicesAndAudio(art);
            }

            void ReadVoicesAndAudio(Dictionary<string, object> art)
            {
                if (Get(pack, "voices") != null)
                {
                    Assume("voices-jp", "Forge 的 voices 是默认配音，文档写的是日文，所以写入 audio.voiceJp。", "Forge voices are the default dub, documented as Japanese, so they were written to audio.voiceJp.");
                    PutVoices("voices", new List<object> { "audio", "voiceJp" }, Get(pack, "voices"));
                    rewrittenAssets.Add("voices → audio.voiceJp");
                }
                if (IsObj(Get(pack, "voiceLangs")))
                {
                    foreach (var kv in (Dictionary<string, object>)Get(pack, "voiceLangs"))
                    {
                        string code = I18nPacks.CanonicalLang(kv.Key);
                        string tree = code == "zh" || code == "cn" ? "voice" : code == "ja" || code == "jp" ? "voiceJp" : code == "en" ? "voiceEn"
                            : code == "ko" || code == "kr" ? "voiceKr" : null;
                        if (tree == "voice")
                        {
                            Assume("voice-cn", "voiceLangs.cn 写入 audio.voice（中文配音）。", "voiceLangs.cn was written to audio.voice (the Chinese dub).");
                            PutVoices("voiceLangs." + kv.Key, new List<object> { "audio", "voice" }, kv.Value);
                            rewrittenAssets.Add("voiceLangs." + kv.Key + " → audio.voice");
                        }
                        else if (tree != null)
                        {
                            PutVoices("voiceLangs." + kv.Key, new List<object> { "audio", tree }, kv.Value);
                            rewrittenAssets.Add("voiceLangs." + kv.Key + " → audio." + tree);
                        }
                        else Skip("voiceLangs." + kv.Key, "这一档配音没有对应的语音表（只有中文、日文、英文、韩文），没有导入。",
                            "There is no voice table for this dub (only Chinese, Japanese, English and Korean), so it was not imported.");
                    }
                }
                var audio = IsObj(Get(art, "audio")) ? (Dictionary<string, object>)Get(art, "audio") : null;
                var bgmKeys = new HashSet<string>(StringComparer.Ordinal) { "lobby", "prep", "combat", "unite", "boss" };
                if (IsObj(Get(audio, "bgm")))
                {
                    Assume("art-audio", "art.audio 不是 Forge 的正式表。形状对得上的音轨和音效仍然写入。", "art.audio is not an official Forge table. Tracks and sounds whose shape matches were still written.");
                    foreach (var kv in (Dictionary<string, object>)Get(audio, "bgm"))
                    {
                        if (!bgmKeys.Contains(kv.Key))
                        {
                            Skip("art.audio.bgm." + kv.Key, "背景音乐只接受 lobby、prep、combat、unite、boss，没有导入。", "Music only accepts lobby, prep, combat, unite and boss, so this was not imported.");
                            continue;
                        }
                        object file = kv.Value is string ? kv.Value : IsObj(kv.Value) ? Get(kv.Value, "loop") : null;
                        var got = file is string ? TakeMedia(files, used, file, "audio") : null;
                        if (got == null || got.error != null)
                        {
                            Skip("art.audio.bgm." + kv.Key, "音乐文件不在包里，没有导入。", "The music file is not in the pack, so it was not imported.");
                            continue;
                        }
                        SetAt(assets, new List<object> { "audio", "bgm", kv.Key }, KitShared.M("loop", got.dest));
                        Remember(got.src, got.dest);
                        importedAssets.Add("audio.bgm." + kv.Key + " ← " + got.src);
                    }
                }
                if (IsObj(Get(audio, "bossBgm")))
                {
                    Assume("art-audio", "art.audio 不是 Forge 的正式表。形状对得上的音轨和音效仍然写入。", "art.audio is not an official Forge table. Tracks and sounds whose shape matches were still written.");
                    foreach (var kv in (Dictionary<string, object>)Get(audio, "bossBgm"))
                    {
                        if (!Visual.IsAssetKey(kv.Key))
                        {
                            Skip("art.audio.bossBgm." + Slice80(JsStr(kv.Key)), "boss 音乐的 id 不合规，没有导入。", "The boss-music id is not a valid asset key, so it was not imported.");
                            continue;
                        }
                        PutTrack(new List<object> { "audio", "bossBgm", kv.Key }, kv.Value, "art.audio.bossBgm." + kv.Key);
                    }
                }
                var sfxUnitAudio = new HashSet<string>(StringComparer.Ordinal) { "attack", "hit", "skill", "die", "born" };
                var sfxUnitMaps = new HashSet<string>(StringComparer.Ordinal) { "skills", "attacks", "hits" };
                if (IsObj(Get(audio, "sfx")))
                {
                    var sfx = (Dictionary<string, object>)Get(audio, "sfx");
                    Assume("art-audio", "art.audio 不是 Forge 的正式表。形状对得上的音轨和音效仍然写入。", "art.audio is not an official Forge table. Tracks and sounds whose shape matches were still written.");
                    foreach (var bucket in new[] { "ui", "battle" })
                    {
                        var block = Get(sfx, bucket);
                        if (block == null) continue;
                        if (!IsObj(block))
                        {
                            Skip("art.audio.sfx." + bucket, "音效表不是对象，没有导入。", "The sound table is not an object, so it was not imported.");
                            continue;
                        }
                        foreach (var kv in (Dictionary<string, object>)block)
                        {
                            if (!Visual.IsAssetKey(kv.Key) || !(kv.Value is string))
                            {
                                Skip("art.audio.sfx." + bucket + "." + Slice80(JsStr(kv.Key)), "音效要是一个 .mp3 / .ogg 路径，没有导入。", "A sound must be one .mp3 / .ogg path, so it was not imported.");
                                continue;
                            }
                            var got = TakeMedia(files, used, kv.Value, "audio");
                            if (got == null || got.error != null)
                            {
                                Skip("art.audio.sfx." + bucket + "." + kv.Key, "音效文件不在包里，或扩展名不是 .mp3 / .ogg，没有导入。", "The sound file is missing, or it is not .mp3 / .ogg, so it was not imported.");
                                continue;
                            }
                            SetAt(assets, new List<object> { "audio", "sfx", bucket, kv.Key }, got.dest);
                            Remember(got.src, got.dest);
                            importedAssets.Add("audio.sfx." + bucket + "." + kv.Key + " ← " + got.src);
                        }
                    }
                    if (Get(sfx, "units") != null && !IsObj(Get(sfx, "units")))
                        Skip("art.audio.sfx.units", "干员音效不是对象，没有导入。", "Unit sounds are not an object, so they were not imported.");
                    if (IsObj(Get(sfx, "units")))
                    {
                        foreach (var kv in (Dictionary<string, object>)Get(sfx, "units"))
                        {
                            if (!Visual.IsAssetKey(kv.Key) || !IsObj(kv.Value))
                            {
                                Skip("art.audio.sfx.units." + Slice80(JsStr(kv.Key)), "干员音效写得不对，没有导入。", "This unit-sound entry is not usable, so it was not imported.");
                                continue;
                            }
                            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
                            foreach (var field in ((Dictionary<string, object>)kv.Value))
                            {
                                if (sfxUnitAudio.Contains(field.Key) && field.Value is string)
                                {
                                    var got = TakeMedia(files, used, field.Value, "audio");
                                    if (got == null || got.error != null)
                                    {
                                        Skip("art.audio.sfx.units." + kv.Key + "." + field.Key, "音效文件不在包里，或扩展名不是 .mp3 / .ogg，没有导入。", "The sound file is missing, or it is not .mp3 / .ogg, so it was not imported.");
                                        continue;
                                    }
                                    outp[field.Key] = got.dest;
                                    Remember(got.src, got.dest);
                                }
                                else if (sfxUnitMaps.Contains(field.Key) && IsObj(field.Value))
                                {
                                    var map = new Dictionary<string, object>(StringComparer.Ordinal);
                                    foreach (var idx in (Dictionary<string, object>)field.Value)
                                    {
                                        if (!System.Text.RegularExpressions.Regex.IsMatch(idx.Key, "^[0-9]{1,2}$") || !(idx.Value is string))
                                        {
                                            Skip("art.audio.sfx.units." + kv.Key + "." + field.Key + "." + Slice80(JsStr(idx.Key)),
                                                "分组音效的序号必须是 0–99，值是一个音频路径，没有导入。",
                                                "A grouped sound index must be 0–99 and its value one audio path, so it was not imported.");
                                            continue;
                                        }
                                        var got = TakeMedia(files, used, idx.Value, "audio");
                                        if (got == null || got.error != null)
                                        {
                                            Skip("art.audio.sfx.units." + kv.Key + "." + field.Key + "." + idx.Key, "音效文件不在包里，或扩展名不是 .mp3 / .ogg，没有导入。", "The sound file is missing, or it is not .mp3 / .ogg, so it was not imported.");
                                            continue;
                                        }
                                        map[idx.Key] = got.dest;
                                        Remember(got.src, got.dest);
                                    }
                                    if (map.Count > 0) outp[field.Key] = map;
                                }
                                else Skip("art.audio.sfx.units." + kv.Key + "." + field.Key,
                                    "这个音效字段对不上（只要 attack、hit、skill、die、born，或 skills / attacks / hits），没有导入。",
                                    "This sound field does not match (attack, hit, skill, die, born, or skills / attacks / hits), so it was not imported.");
                            }
                            if (outp.Count > 0)
                            {
                                SetAt(assets, new List<object> { "audio", "sfx", "units", kv.Key }, outp);
                                importedAssets.Add("audio.sfx.units." + kv.Key);
                            }
                        }
                    }
                    foreach (var k in sfx.Keys.ToList())
                        if (k != "ui" && k != "battle" && k != "units")
                            Skip("art.audio.sfx." + k, "音效只接受 ui、battle、units，没有导入。", "Sounds only accept ui, battle and units, so this was not imported.");
                }
                if (audio != null)
                    foreach (var k in audio.Keys.ToList())
                        if (k != "bgm" && k != "sfx" && k != "bossBgm")
                            Skip("art.audio." + k, "这个音频字段对不上，没有导入。", "This audio field does not match, so it was not imported.");
            }

            // ---- skins（1349–1374）-------------------------------------------------------------------

            void ReadSkins()
            {
                if (!(Get(pack, "skins") is List<object> skins)) return;
                foreach (var skinRaw in skins)
                {
                    if (!IsObj(skinRaw) || !(Get(skinRaw, "charId") is string charId))
                    {
                        Skip("skins", "一条时装没有 charId，没有导入。", "A skin has no charId, so it was not imported.");
                        continue;
                    }
                    var skin = (Dictionary<string, object>)skinRaw;
                    string key = Get(skin, "id") is string skinId && Visual.IsSkinKey(skinId) ? skinId : null;
                    if (key != null)
                    {
                        Assume("skins-variants",
                            "Forge 的多套时装各自写进该干员的 skins 变体（键是时装 id）。外观插件叠到清单上之后，干员调配和自选详情的皮肤一栏会列出这个 id，玩家用 room.skins 穿上。",
                            "Each Forge outfit is written as that operator's own skins variant (keyed by the outfit's id). Once the cosmetic plugin is composed onto the manifest, the skin section in operator setup and the DIY detail lists that id, and the player wears it with room.skins.");
                        string name = Get(skin, "name") is string n ? n.Trim() : "";
                        if (name.Length > 0 && CpLen(name) <= 64)
                            SetAt(assets, new List<object> { "chars", charId, "skins", key, "name" }, name);
                        else if (name.Length > 0)
                            Skip("skins." + key + ".name", "时装的显示名不在 1–64 字以内，没有写入。", "The outfit's display name is not within 1–64 characters, so it was not written.");
                        if (IsObj(Get(skin, "art")))
                        {
                            var art = (Dictionary<string, object>)Get(skin, "art");
                            foreach (var field in CHAR_FIELDS)
                                if (art.TryGetValue(field, out var v) && v is string)
                                    PutFileAt(new List<object> { "chars", charId, "skins", key, field }, v);
                            if (IsObj(Get(Get(art, "spine"), "front")))
                                PutSpine(new List<object> { "chars", charId, "skins" }, key, new[] { "spine", "front" }, Get(Get(art, "spine"), "front"));
                        }
                    }
                    else
                    {
                        Assume("skins", "Forge 的时装没有能当皮肤键的 id，收成该干员的一份外观叠加，不会成为皮肤栏里的一行。",
                            "A Forge outfit has no id a skin key can use, so it was collapsed into one overlay of that operator and is not a row in the skin picker.");
                        if (IsObj(Get(skin, "art")))
                        {
                            var art = (Dictionary<string, object>)Get(skin, "art");
                            foreach (var field in CHAR_FIELDS)
                                if (art.TryGetValue(field, out var v) && v is string)
                                    PutImage(new List<object> { "chars" }, charId, new[] { field }, v);
                            if (IsObj(Get(Get(art, "spine"), "front")))
                                PutSpine(new List<object> { "chars" }, charId, new[] { "spine", "front" }, Get(Get(art, "spine"), "front"));
                        }
                    }
                    if (IsObj(Get(skin, "voices")))
                        PutVoices("skins." + (Get(skin, "id") is string sid ? sid : charId), new List<object> { "audio", "voiceJp" },
                            new Dictionary<string, object>(StringComparer.Ordinal) { [charId] = Get(skin, "voices") });
                }
            }

            // ---- 结果（RolesAndMeta 在 Tail 文件里）---------------------------------------------------
            ForgePlanResult Result() => PlanFinish();
        }

        /// <summary>`planForgeImport(files, opts)`：包 → meta（含所有报告行）与产品 roles。</summary>
        public static ForgePlanResult PlanForgeImport(ForgeFiles files, ForgePlanOptions opts)
            => new Planner(files, opts).Run();
    }
}
