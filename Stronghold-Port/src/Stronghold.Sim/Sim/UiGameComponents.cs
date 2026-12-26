// Stronghold.Sim / UiGameComponents.cs
//
// 逐行移植自 public/js/ui/gameComponents.js 的**非 DOM 面**：
//   * `GAME_FILES` —— 对局内页面要预载的数据文件；
//   * `diyToken(id)` —— 自选干员的召唤物（`data/backups.json` 的 `tokens`，只认自有键、只认字符串 id）；
//   * `makeLookups(ready)` —— 一整套同步查找器：`data.lookup(...)` 逐表转发，`token` 再加 backups 的召唤物兜底。
// 组件本体（Preact）留在宿主。查找器由宿主注入（客户端 `data` / 服务端 `ServerData.Lookup` 都行）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class UiGameComponents
    {
        public static readonly List<string> GAME_FILES = new List<string>
        {
            "config", "assets", "chess", "bonds", "items", "bands", "enemies", "bosses", "stages", "tokens",
            "choices", "effects", "garrisons", "factions", "local", "backups",
        };

        static object Get(object d, string k)
            => d is Dictionary<string, object> m && m.TryGetValue(k, out var v) ? v : null;

        /// <summary>`diyToken(id)`：`backups.tokens[id]`（自有键），id 不是字符串 ⇒ null。</summary>
        public static object DiyToken(object id, object backups)
        {
            if (!(id is string key)) return null;
            var tokens = Get(backups, "tokens") as Dictionary<string, object>;
            return tokens != null && tokens.ContainsKey(key) ? tokens[key] : null;
        }

        /// <summary>`makeLookups(ready)` 的结果。函数字段在 C# 里是委托。</summary>
        public sealed class Lookups
        {
            public bool ready;
            public object m, config, factions, choices, backups;
            public Func<object, object> chess, bond, item, band, enemy, boss, stage, token, effect, garrison, list;
        }

        public static Lookups MakeLookups(bool ready, Func<string, object, object> lookup, Func<string, object> get,
            Func<string, object> list)
        {
            lookup = lookup ?? ((f, id) => null);
            get = get ?? (_ => null);
            list = list ?? (_ => new List<object>());
            return new Lookups
            {
                ready = ready,
                m = get("assets"),
                config = get("config"),
                chess = id => lookup("chess", id),
                bond = id => lookup("bonds", id),
                item = id => lookup("items", id),
                band = id => lookup("bands", id),
                enemy = k => lookup("enemies", k),
                boss = id => lookup("bosses", id),
                stage = id => lookup("stages", id),
                token = id =>
                {
                    var r = lookup("tokens", id);
                    return Json.Truthy(r) ? r : DiyToken(id, get("backups"));
                },
                effect = id => lookup("effects", id),
                garrison = id => lookup("garrisons", id),
                factions = get("factions"),
                choices = get("choices"),
                backups = get("backups"),
                list = name => list(name as string),
            };
        }
    }
}
