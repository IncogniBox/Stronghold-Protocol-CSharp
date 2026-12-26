// Stronghold.Sim / BattleMusic.cs
//
// 逐行移植自 ui/battleMusic.js 的纯逻辑：战斗侧 BGM key 的判定、存盘曲目的归一、快照、
// 选曲后的记录，以及 sync 里「现在该不该响」的合取。媒体元素 / 音频图 / 订阅由宿主负责。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class BattleMusic
    {
        /// <summary>本浏览器保存曲目的键（localStorage）。</summary>
        public const string PREF = "battleMusic";
        /// <summary>曲名的最长字符数（JS 的 slice(0, 180)）。</summary>
        public const int NAME_MAX = 180;

        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool Truthy(object v) => Json.Truthy(v);

        static string Slice180(string s) => s.Length <= NAME_MAX ? s : s.Substring(0, NAME_MAX);

        static string JsStringValue(object v)
        {
            if (v == null) return "null";
            if (ReferenceEquals(v, JsJson.Undefined)) return "undefined";
            return DataUtils.JsString(v);
        }

        /// <summary>战斗侧接管哪些 BGM key：除 `lobby` 外的全部字符串。</summary>
        public static bool IsBattleKey(object key) => key is string s && !string.Equals(s, "lobby", StringComparison.Ordinal);

        /// <summary>
        /// 存的曲目归一：不是对象 / `url` 不是非空字符串 ⇒ null；否则
        /// `{ id: String(id || url), name: String(name || '').slice(0, 180), url }`。
        /// </summary>
        public static Dictionary<string, object> Normalize(object v)
        {
            if (!(v is Dictionary<string, object> o)) return null;
            if (!(Get(o, "url") is string url) || url.Length == 0) return null;
            object id = Get(o, "id");
            string idText = JsStringValue(Truthy(id) ? id : url);
            object name = Get(o, "name");
            string nameText = Slice180(Truthy(name) ? JsStringValue(name) : "");
            return KitShared.M("id", idText, "name", nameText, "url", url);
        }

        /// <summary>`snapshot()`：面板显示用的 `{ id, name, hasTrack, playing, failed }`。</summary>
        public static Dictionary<string, object> Snapshot(Dictionary<string, object> saved, bool playing, bool failed)
        {
            object id = saved != null && Truthy(Get(saved, "id")) ? Get(saved, "id") : "";
            object name = saved != null && Truthy(Get(saved, "name")) ? Get(saved, "name") : "";
            bool hasTrack = saved != null && Truthy(Get(saved, "url"));
            return KitShared.M("id", id, "name", name, "hasTrack", hasTrack, "playing", playing, "failed", failed);
        }

        /// <summary>选了一首曲目后要存下的记录（`pick(track)` 的 saved）；没选（null）⇒ null。</summary>
        public static Dictionary<string, object> Pick(object track)
        {
            if (!(track is Dictionary<string, object> o)) return null;
            string idText = JsStringValue(o.ContainsKey("id") ? o["id"] : JsJson.Undefined);
            object name = Get(o, "name");
            string nameText = Slice180(Truthy(name) ? JsStringValue(name) : "");
            return KitShared.M("id", idText, "name", nameText, "url", Get(o, "url"));
        }

        /// <summary>
        /// sync 的播放入口：战斗 + 有曲目 + 没播坏 + 没静音 + 页面可见 + 首领曲没接管。
        /// </summary>
        public static bool Want(bool battleNow, bool hasSaved, bool failed, bool bgmSilent, bool hidden, bool bossMusicOn)
            => battleNow && hasSaved && !failed && !bgmSilent && !hidden && !bossMusicOn;
    }
}
