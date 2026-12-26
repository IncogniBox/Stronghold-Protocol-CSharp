// Stronghold.Sim / UiSkinsWrites.cs
//
// 逐行移植自 public/js/ui/skins.js 的写入口（store 那半）：整套替换、选一个、清一个、读一个。
// 清洗器是 Skins.ParseStoredSkins（与协议 isSkinSelection 同一个上限）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class UiSkinsWrites
    {
        public const string SKINS_PREF = "skins";
        public const string SKINS_KEY = "skins";
        public const string SKINS_SYNC_KEY = "skinsSync";

        static string Str(object v) => v is string s && s.Length > 0 ? s : null;

        /// <summary>`setSkins(entries)`：整套替换（清洗后）。</summary>
        public static Dictionary<string, object> SetSkins(object entries) => Skins.ParseStoredSkins(entries);

        /// <summary>`setSkin(charId, skinId)`：两个都非空才写；返回新的整套选择，或 null（不写）。</summary>
        public static Dictionary<string, object> SetSkin(object current, object charId, object skinId)
        {
            string id = Str(charId), skin = Str(skinId);
            if (id == null || skin == null) return null;
            var next = new Dictionary<string, object>(Skins.ParseStoredSkins(current), StringComparer.Ordinal) { [id] = skin };
            return Skins.ParseStoredSkins(next);
        }

        /// <summary>`clearSkin(charId)`：这个干员本来没有选择就什么都不做（返回 null）。</summary>
        public static Dictionary<string, object> ClearSkin(object current, object charId)
        {
            string id = Str(charId);
            var next = new Dictionary<string, object>(Skins.ParseStoredSkins(current), StringComparer.Ordinal);
            if (id == null || !next.ContainsKey(id)) return null;
            next.Remove(id);
            return Skins.ParseStoredSkins(next);
        }

        /// <summary>`skinFor(charId)`：这个浏览器为某个干员选的那一套，或 null。</summary>
        public static string SkinFor(object entries, object charId)
        {
            string id = Str(charId);
            if (id == null) return null;
            var table = Skins.ParseStoredSkins(entries);
            return table.TryGetValue(id, out var v) ? Str(v) : null;
        }
    }
}
