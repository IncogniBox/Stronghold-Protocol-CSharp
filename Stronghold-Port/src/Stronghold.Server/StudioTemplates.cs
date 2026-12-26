using System.Text.RegularExpressions;
using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/studio/templates/*.js` 的槽位那一半：一个模板为一个目标填的地方（`{ at, kind, field, dir, base }`）。
    /// `at` 是资产覆盖层里的路径；`kind` 是那里的值（image / spine / audio / audioList / track）；`field` 是页面
    /// 给它起的名字；`dir` + `base` 是它的文件落到哪里。
    /// </summary>
    internal static class StudioTemplates
    {
        internal sealed class Template
        {
            public string Id;
            public string Class;
            public string[] Kinds;
            /// <summary>`templates/*.js` 有没有 `build`（没有的四个外观模板可以直接新建）。</summary>
            public bool Built;
            /// <summary>`slots(target, manifest)`；没有槽位的模板是 null。</summary>
            public Func<Dictionary<string, object>, Dictionary<string, object>, List<Dictionary<string, object>>> Slots;
        }

        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;
        static object Get(Dictionary<string, object> o, string k)
            => o != null && o.TryGetValue(k, out var v) ? v : null;

        /// <summary>`templates/art.js keyDir`：`[^A-Za-z0-9._-]+` → `_`。</summary>
        static readonly Regex KeyDirJunk = new("[^A-Za-z0-9._-]+", RegexOptions.Compiled);
        public static string KeyDir(string key) => KeyDirJunk.Replace(key ?? "", "_");

        static Dictionary<string, object> Slot(List<object> at, string kind, string field, string dir, string baseName)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["at"] = at,
                ["kind"] = kind,
                ["field"] = field,
                ["dir"] = dir,
                ["base"] = baseName,
            };

        static List<object> At(List<object> container, params object[] tail)
        {
            var at = new List<object>(container ?? new List<object>());
            at.AddRange(tail);
            return at;
        }

        static List<Dictionary<string, object>> Empty(Dictionary<string, object> t, Dictionary<string, object> m)
            => new List<Dictionary<string, object>>();

        static List<Dictionary<string, object>> Art(Dictionary<string, object> t, Dictionary<string, object> m)
        {
            var outp = new List<Dictionary<string, object>>();
            if (t == null) return outp;
            string kind = (string)Get(t, "kind"), key = (string)Get(t, "key");
            var container = Get(t, "container") as List<object>;
            string dir = "art/" + KeyDir(key);
            string[] fields = kind switch
            {
                "operator" => new[] { "avatar", "avatarE2", "portrait", "portraitE2" },
                "token" => new[] { "avatar" },
                "enemy" => new[] { "icon" },
                _ => null,
            };
            if (fields != null)
            {
                foreach (var field in fields) outp.Add(Slot(At(container, key, field), "image", field, dir, field));
                return outp;
            }
            if (kind == "item" || kind == "bond" || kind == "band" || kind == "ui")
                outp.Add(Slot(At(container, key), "image", "icon", dir, "icon"));
            return outp;
        }

        static List<Dictionary<string, object>> Spine(Dictionary<string, object> t, Dictionary<string, object> m)
        {
            var outp = new List<Dictionary<string, object>>();
            if (t == null) return outp;
            string kind = (string)Get(t, "kind"), key = (string)Get(t, "key");
            var container = Get(t, "container") as List<object>;
            string dir = "spine/" + KeyDir(key);
            if (kind == "operator")
            {
                foreach (var side in new[] { "front", "back" })
                    outp.Add(Slot(At(container, key, "spine", side), "spine", side, dir + "/" + side, KeyDir(key)));
            }
            else if (kind == "token" || kind == "enemy")
                outp.Add(Slot(At(container, key, "spine"), "spine", "spine", dir, KeyDir(key)));
            return outp;
        }

        static readonly string[] VoiceDefault = { "start", "select", "place", "skill1", "skill2", "skill3", "die" };

        static List<Dictionary<string, object>> Voice(Dictionary<string, object> t, Dictionary<string, object> m)
        {
            var outp = new List<Dictionary<string, object>>();
            if (t == null || (string)Get(t, "kind") != "operator") return outp;
            string key = (string)Get(t, "key");
            var audio = Obj(Get(m, "audio"));
            foreach (var (book, dub) in new[] { ("voice", "cn"), ("voiceJp", "jp") })
            {
                var lines = Obj(Get(Obj(Get(audio, book)), key));
                // 安装里这个干员的台词（安装里新加的干员：常见的那几句）
                IEnumerable<string> keys = lines != null
                    ? lines.Keys
                    : book == "voice" ? VoiceDefault : Array.Empty<string>();
                foreach (var line in keys)
                    outp.Add(Slot(new List<object> { "audio", book, key, line }, "audioList",
                        book + "." + line, "voice/" + KeyDir(key) + "/" + dub, line));
            }
            return outp;
        }

        static readonly string[] UnitSounds = { "attack", "hit", "skill", "die", "born" };

        static List<Dictionary<string, object>> Audio(Dictionary<string, object> t, Dictionary<string, object> m)
        {
            var outp = new List<Dictionary<string, object>>();
            if (t == null) return outp;
            string kind = (string)Get(t, "kind"), key = (string)Get(t, "key");
            var container = Get(t, "container") as List<object>;
            if (kind == "music")
                outp.Add(Slot(At(container, key), "track", "track", "music/" + KeyDir(key), "loop"));
            else if (kind == "sound")
            {
                string group = Json.Truthy(Get(t, "group")) ? (string)Get(t, "group") : "ui";
                outp.Add(Slot(At(container, key), "audio", "sound",
                    "sound/" + group + "/" + KeyDir(key), KeyDir(key)));
            }
            else if (kind == "operator" || kind == "token" || kind == "enemy")
            {
                foreach (var field in UnitSounds)
                    outp.Add(Slot(new List<object> { "audio", "sfx", "units", key, field }, "audio",
                        field, "sound/units/" + KeyDir(key), field));
            }
            return outp;
        }

        static List<Dictionary<string, object>> Bond(Dictionary<string, object> t, Dictionary<string, object> m)
        {
            var outp = new List<Dictionary<string, object>>();
            if (t == null) return outp;
            string key = (string)Get(t, "key");
            outp.Add(Slot(new List<object> { "bonds", key }, "image", "icon", "assets/" + key, "icon"));
            return outp;
        }

        /// <summary>`templates/index.js TEMPLATES`：每个模板的 id / 类 / 目标 kinds / slots，顺序就是列表的顺序。</summary>
        public static readonly Template[] List =
        {
            new Template { Id = "art", Class = "cosmetic", Kinds = new[] { "operator", "token", "enemy", "item", "bond", "band", "ui" }, Slots = Art },
            new Template { Id = "spine", Class = "cosmetic", Kinds = new[] { "operator", "token", "enemy" }, Slots = Spine },
            new Template { Id = "voice", Class = "cosmetic", Kinds = new[] { "operator" }, Slots = Voice },
            new Template { Id = "audio", Class = "cosmetic", Kinds = new[] { "music", "sound", "operator", "token", "enemy" }, Slots = Audio },
            new Template { Id = "numbers", Class = "content", Kinds = new[] { "operator", "enemy", "bond", "item" }, Built = true, Slots = Empty },
            new Template { Id = "operator", Class = "content", Kinds = new[] { "operator" }, Built = true, Slots = Empty },
            new Template { Id = "dsl", Class = "content", Kinds = new string[0], Built = true, Slots = Empty },
            new Template { Id = "meta", Class = "content", Kinds = new string[0], Built = true, Slots = Empty },
            new Template { Id = "mode", Class = "content", Kinds = new string[0], Built = true, Slots = Empty },
            new Template { Id = "ui", Class = "ui", Kinds = new string[0], Built = true, Slots = Empty },
            new Template { Id = "script", Class = "script", Kinds = new string[0], Built = true, Slots = Empty },
            new Template { Id = "bond", Class = "content", Kinds = new string[0], Built = true, Slots = Bond },
            new Template { Id = "item", Class = "content", Kinds = new[] { "item" }, Built = true, Slots = Empty },
            new Template { Id = "trait", Class = "content", Kinds = new[] { "operator" }, Built = true, Slots = Empty },
            new Template { Id = "offers", Class = "content", Kinds = new string[0], Built = true, Slots = Empty },
            new Template { Id = "rules", Class = "content", Kinds = new string[0], Built = true, Slots = Empty },
            new Template { Id = "theme", Class = "cosmetic", Kinds = new string[0], Built = true, Slots = Empty },
            new Template { Id = "notices", Class = "cosmetic", Kinds = new string[0], Built = true, Slots = Empty },
            new Template { Id = "fx", Class = "content", Kinds = new[] { "operator" }, Built = true, Slots = Empty },
            new Template { Id = "skins", Class = "cosmetic", Kinds = new[] { "operator" }, Built = true, Slots = Empty },
        };

        /// <summary>`templateById`：id 的模板，或 null。</summary>
        public static Template ById(string id)
            => id == null ? null : Array.Find(List, t => t.Id == id);

        /// <summary>`tpl.slots(t, manifest)`（kinds 不含目标的那种由调用方直接给空表）。</summary>
        public static List<Dictionary<string, object>> SlotsOf(Template tpl, Dictionary<string, object> target,
            Dictionary<string, object> manifest)
            => tpl.Slots(target, manifest);

        static Dictionary<string, object> Nest(List<object> container, string key, object value)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            Dictionary<string, object> node = outp;
            for (int i = 0; i < (container?.Count ?? 0); i++)
            {
                string k = (string)container[i];
                var next = i == container.Count - 1 && key != null
                    ? new Dictionary<string, object>(StringComparer.Ordinal) { [key] = value }
                    : new Dictionary<string, object>(StringComparer.Ordinal);
                node[k] = next;
                node = next;
            }
            return outp;
        }

        static readonly string[] RecordKinds = { "operator", "token", "enemy" };
        static readonly string[] WholeKinds = { "item", "bond", "band", "ui" };

        /// <summary>`templates/*.js overlay(target)`：新插件的 `assets` 部分（还没放文件）。</summary>
        public static Dictionary<string, object> Overlay(Template tpl, Dictionary<string, object> t)
        {
            var empty = new Dictionary<string, object>(StringComparer.Ordinal);
            if (t == null) return empty;
            string kind = (string)Get(t, "kind"), key = (string)Get(t, "key");
            var container = Get(t, "container") as List<object> ?? new List<object>();
            if (tpl.Id == "art")
            {
                if (Array.IndexOf(RecordKinds, kind) >= 0)
                    return Nest(container, key, new Dictionary<string, object>(StringComparer.Ordinal));
                if (Array.IndexOf(WholeKinds, kind) >= 0) return Nest(container, null, null);
                return empty;
            }
            if (tpl.Id == "spine") return Nest(container, key, new Dictionary<string, object>(StringComparer.Ordinal));
            if (tpl.Id == "voice") return Nest(new List<object> { "audio", "voice" }, key, new Dictionary<string, object>(StringComparer.Ordinal));
            if (tpl.Id == "audio")
            {
                if (Array.IndexOf(RecordKinds, kind) >= 0)
                    return Nest(new List<object> { "audio", "sfx", "units" }, key, new Dictionary<string, object>(StringComparer.Ordinal));
                return Nest(container, null, null);
            }
            return empty;
        }

        /// <summary>
        /// `templates/readme.js readmeOf`：新插件文件夹里的 README.md（中英双语；模板不同换两句话）。
        /// </summary>
        public static string ReadmeOf(string id, string name, string template, Dictionary<string, object> target)
        {
            var steps = new Dictionary<string, string[]>(StringComparer.Ordinal)
            {
                ["art"] = new[]
                {
                    "把图片拖到工作台里对应的格子上（头像、立绘 …）；或者把图片放进 art/ 文件夹，在 plugin.json 的 \"assets\" 里写上它的路径。",
                    "Drop pictures on their places in the studio (avatar, portrait …), or put them into art/ and name their paths in \"assets\" of plugin.json.",
                },
                ["spine"] = new[]
                {
                    "把用 Spine 3.8 导出的 .skel、.atlas 和贴图 .png 一起拖到「正面 / 背面」格子上，然后点「打包」——打包会读出模型的动画。",
                    "Drop the .skel, the .atlas and the .png pages exported with Spine 3.8 together on the front / back place, then press 打包 (pack): it reads the model's clips.",
                },
                ["voice"] = new[]
                {
                    "每一句语音一个格子：把 .mp3 或 .ogg 拖进去，就替换这一句（可以放多个，轮流播放）。",
                    "One place per line: drop an .mp3 or .ogg on it to replace that line (several play in turn).",
                },
                ["audio"] = new[]
                {
                    "把 .mp3 或 .ogg 拖到音乐或音效的格子上；音乐可以另放一段只播一次的前奏。",
                    "Drop an .mp3 or .ogg on the music or sound place; a track may have an intro played once before its loop.",
                },
            };
            if (!steps.TryGetValue(template ?? "", out var step)) step = steps["art"];
            string what = target != null ? Get(target, "name") + "（" + Get(target, "key") + "）" : "";
            string zh = step[0], en = step[1];
            return "# " + name + " · plugins/" + id + "/\n\n"
                + (what.Length > 0 ? "外观插件，替换：" + what + "。" : "外观插件。") + "\n\n"
                + "1. " + zh + "\n"
                + "2. 在工作台的预览里和原版并排对比；改动几秒内就会出现在游戏里（你自己是房主的房间、或单人房间会自动重新应用）。\n"
                + "3. 点「打包」生成 plugin.lock.json 并下载 zip；命令行：`node tools/plugin.mjs check " + id + "`、`node tools/plugin.mjs pack " + id + " --zip`。\n\n"
                + "不要把官方游戏的文件放进插件；可以引用本安装已有的素材（{ \"ref\": \"…\" }）。\n"
                + "文件格式：docs/PLUGINS.md §9；新手指南：docs/PLUGIN-GUIDE.md。\n\n"
                + "---\n\n"
                + "A cosmetic plugin" + (what.Length > 0 ? " replacing " + Get(target, "key") : "") + ".\n\n"
                + "1. " + en + "\n"
                + "2. Compare it with the original side by side in the studio's preview; a change shows in the game within seconds (a room you\n"
                + "   host, or a single-player room, applies it again by itself).\n"
                + "3. Press 打包 (pack) to write plugin.lock.json and download the zip; on the command line:\n"
                + "   `node tools/plugin.mjs check " + id + "`, `node tools/plugin.mjs pack " + id + " --zip`.\n\n"
                + "Never put files of the official game in a plugin; refer to the installation's art instead ({ \"ref\": \"…\" }).\n"
                + "The format: docs/PLUGINS.md §9; the beginner's guide (Chinese): docs/PLUGIN-GUIDE.md.\n";
        }
    }
}
